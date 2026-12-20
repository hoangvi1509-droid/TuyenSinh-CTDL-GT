using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace TuyenSinh.SqlSandbox;

internal static class RelationalChecks
{
    private static void Require(bool condition,string name)
    { if(!condition)throw new InvalidOperationException("Đối chiếu lỗi: "+name); }
    private static async Task RejectedAsync(Func<Task> action,params int[] numbers)
    {
        try { await action(); }
        catch(SqlException e) when(numbers.Contains(e.Number)) {return;}
        catch(DbUpdateException e) when(e.InnerException is SqlException sql && numbers.Contains(sql.Number)) {return;}
        throw new InvalidOperationException("Đối chiếu lỗi: ràng buộc SQL không từ chối ghi sai.");
    }

    public static async Task RunAsync(Func<SandboxContext> open,SourceBundle source)
    {
        string period=FixtureImporter.PeriodCode;
        await using(var db=open())
        {
            // Không có FK đến revision giả; không gán chéo kỳ/phiếu.
            await RejectedAsync(()=>db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO dbo.ReviewQueue(PeriodCode,[Sequence],Code,Revision,Active)
                VALUES({period},9999,{"KHONG-TON-TAI"},1,1)
                """),547);
            Console.WriteLine("PASS composite FK từ chối hồ sơ/phiên bản không tồn tại");
            var first=await db.Queue.AsNoTracking().Where(x=>x.PeriodCode==period && x.Active).OrderBy(x=>x.Sequence).FirstAsync();
            await RejectedAsync(()=>db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO dbo.ReviewQueue(PeriodCode,[Sequence],Code,Revision,Active)
                VALUES({period},9999,{first.Code},{first.Revision},1)
                """),2601,2627);
            Console.WriteLine("PASS filtered unique index chống hai hàng active");
            await RejectedAsync(()=>db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.AcademicScores SET Score=11 WHERE PeriodCode={period} AND Code={"DEMO-FULL"}
                    AND Grade=10 AND SubjectId=1 AND Term={"FULL_YEAR"}
                """),547);
            Console.WriteLine("PASS CHECK giới hạn điểm");
            await RejectedAsync(()=>db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Applications SET CurrentRevision=9999 WHERE PeriodCode={period} AND Code={"DEMO-FULL"}
                """),547);
            Console.WriteLine("PASS FK current revision");
        }
        // Thử rollback trên đợt test riêng; dữ liệu import không bị thay đổi.
        await using(var db=open())
        {
            await using var tx=await db.Database.BeginTransactionAsync();
            db.Periods.Add(new(){Code="ROLLBACK-DEMO",Name="Không được lưu",NextSequence=1});
            await db.SaveChangesAsync();await tx.RollbackAsync();
        }
        await using(var db=open())
            Require(!await db.Periods.AnyAsync(x=>x.Code=="ROLLBACK-DEMO"),"rollback");
        Console.WriteLine("PASS transaction rollback");

        await using(var db=open())
        {
            db.Periods.Add(new(){Code="CONCURRENCY-DEMO",Name="Test rowversion",NextSequence=1});
            await db.SaveChangesAsync();
        }
        await using(var one=open())
        await using(var two=open())
        {
            var a=await one.Periods.SingleAsync(x=>x.Code=="CONCURRENCY-DEMO");
            var b=await two.Periods.SingleAsync(x=>x.Code=="CONCURRENCY-DEMO");
            a.NextSequence=2;await one.SaveChangesAsync();
            b.NextSequence=3;
            bool rejected=false;
            try{await two.SaveChangesAsync();}catch(DbUpdateConcurrencyException){rejected=true;}
            Require(rejected,"rowversion chống ghi đè");
        }
        await using(var db=open())
            Require((await db.Periods.SingleAsync(x=>x.Code=="CONCURRENCY-DEMO")).NextSequence==2,"giữ bản ghi đã commit");
        Console.WriteLine("PASS hai context đồng thời: từ chối stale rowversion");
        await using(var db=open())
            {
            await FixtureImporter.ReconcileAsync(db,source.Workspace,true);
            await SqliteArchive.ReconcileAsync(db,source);
            var repo=new SqlAdmissionRepository(db,period);
            var rows=await repo.ListAsync(0,100);
            var expected=source.Workspace.All().OrderBy(x=>x.Id,StringComparer.Ordinal).ToList();
            Require(rows.Count==expected.Count && rows.Select(x=>x.Code).SequenceEqual(expected.Select(x=>x.Id)),"repository list");
            var page=await repo.ListAsync(0,5);Require(page.Count==5 && page.Select(x=>x.Code).SequenceEqual(rows.Take(5).Select(x=>x.Code)),"repository paging");
            foreach(var app in expected)
            {
                var row=await repo.FindAsync(app.Id);Require(row is not null && row.Revision==app.Revision && row.Name==app.Name && row.State==app.Status.ToString() && row.HasRankingScores==app.HasRankingScores,"repository find");
            }
            var queue=await repo.PendingAsync();Require(queue.Select(x=>x.Code).SequenceEqual(source.Workspace.Pending()),"repository FIFO");
            var doc=source.Documents[0];var copied=await repo.GetDocumentAsync(doc.Code,doc.Id);
            Require(copied is not null && copied.Content.SequenceEqual(doc.Content) && copied.Sha256==SqliteArchive.Sha(doc.Content),"repository BLOB");
            Require(await repo.GetDocumentAsync("OTHER",doc.Id) is null,"repository cross-app deny");
            var other=new SqlAdmissionRepository(db,"OTHER-PERIOD");
            Require((await other.ListAsync(0,5)).Count==0 && (await other.PendingAsync()).Count==0 && await other.FindAsync(expected[0].Id) is null && await other.GetDocumentAsync(doc.Code,doc.Id) is null,"repository cross-period isolation");
            Console.WriteLine("PASS repository: pagination, find, FIFO, document bytes and period/app scope");
        }
        Console.WriteLine("PASS không thay dữ liệu nhập sau kiểm thử lỗi");
    }
}
