using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Internal acceptance-only bridge, not a public migration endpoint or CLI.
/// The sandbox supplies its own generated, closed-writer fixture in ReadOnly mode.</summary>
public sealed partial class SqliteWorkspaceStore
{
    internal sealed class ImportFixtureFailure : Exception { }
    private sealed record FixtureTable(string Name,string[] Columns,string Order,bool Identity=false);
    private static readonly FixtureTable[] FixtureTables=[
        new("workspace",["id","version","snapshot"],"id"),
        new("candidate_access",["applicant_id","phone","receipt_hash","created_utc"],"applicant_id"),
        new("candidate_drafts",["applicant_id","base_revision","etag","saved_utc","expires_utc","payload"],"applicant_id"),
        new("documents",["id","applicant_id","revision","kind","filename","mime","uploaded_utc","content"],"id",true),
        new("ocr_results",["document_id","page","text","tsv","read_utc"],"document_id,page"),
        new("review_activity",["id","applicant_id","revision","officer","action","utc"],"id",true),
        new("review_basis",["round_id","applicant_id","revision","field_id","document_id","page_no"],"round_id,field_id"),
        new("submission_receipts",["seq","applicant_id","request_id","operation","digest","revision","utc"],"seq",true),
        new("appeal_cases",["applicant_id","revision","round_seq","reason","opened","phase","officer","taken","response","decided","final_seq","finished"],"applicant_id,round_seq"),
        new("review_policy",["id","leader","revision"],"id"),
        new("review_opinions",["ticket","applicant_id","revision","officer","created_ms","proposal","phase","decider","commentary","closed_ms","final_seq"],"ticket"),
        new("selection_runs",["seq","plan_rev","store_rev","placed","total","creator","created_ms","stage","payload"],"seq",true),
        new("selection_notices",["applicant_id","run_id","payload"],"applicant_id"),
        new("selection_rules",["id","version","min_total","min_subject","locked"],"id"),
        new("selection_tracks",["code","title","seats","floor_points"],"code"),
        new("selection_choices",["applicant_id","revision","version","nv1","nv2","nv3"],"applicant_id"),
        new("edit_history",["applicant_id","revision","changed_utc","actor_kind","changes_json"],"applicant_id,revision")
    ];
    private static List<object[]> FixtureRows(DbConnection db,DbTransaction tx,string sql)
    {
        using var cmd=Command(db,tx,sql);using var r=cmd.ExecuteReader();var result=new List<object[]>();
        while(r.Read()){var values=new object[r.FieldCount];r.GetValues(values);result.Add(values);}
        return result;
    }
    private static string Columns(FixtureTable table)=>string.Join(",",table.Columns.Select(x=>"["+x+"]"));
    private static bool EqualFixtureValue(object a,object b)
        =>a is byte[] x && b is byte[] y?x.AsSpan().SequenceEqual(y):
          (a is int or long) && (b is int or long)?Convert.ToInt64(a)==Convert.ToInt64(b):Equals(a,b);
    private static void AssertFixture(bool condition,string reason)
    {if(!condition)throw new InvalidDataException("Đối chiếu lỗi: fixture SQL Web "+reason);}

    internal void ImportGeneratedFixture(SqliteConnection source,bool injectFailure=false)
    {
        if(!sqlServer || new SqliteConnectionStringBuilder(source.ConnectionString).Mode!=SqliteOpenMode.ReadOnly)
            throw new InvalidOperationException("Chỉ nhập fixture SQLite read-only vào SQL Server demo.");
        using var sourceTx=source.BeginTransaction(deferred:true);
        AssertFixture(FixtureRows(source,sourceTx,"PRAGMA integrity_check").Single()[0] as string=="ok" &&
            FixtureRows(source,sourceTx,"PRAGMA foreign_key_check").Count==0,"integrity/FK");
        AssertFixture(Convert.ToInt64(FixtureRows(source,sourceTx,"SELECT count(*) FROM review_hold").Single()[0])==0,"nguồn còn lease");
        if(FixtureRows(source,sourceTx,"SELECT name FROM sqlite_master WHERE type='table' AND name='candidate_roster'").Count>0)
            AssertFixture(Convert.ToInt64(FixtureRows(source,sourceTx,"SELECT count(*) FROM candidate_roster").Single()[0])==0,"không chuyển danh sách cấp mã bằng công cụ tạo fixture; giữ kho nguồn");
        if(FixtureRows(source,sourceTx,"SELECT name FROM sqlite_master WHERE type='table' AND name='officer_logins'").Count>0)
            AssertFixture(Convert.ToInt64(FixtureRows(source,sourceTx,"SELECT count(*) FROM officer_logins").Single()[0])==0,"không chuyển tài khoản cá nhân bằng công cụ tạo mẫu");
        if(FixtureRows(source,sourceTx,"SELECT name FROM sqlite_master WHERE type='table' AND name='review_assignments'").Count>0)
            AssertFixture(Convert.ToInt64(FixtureRows(source,sourceTx,"SELECT count(*) FROM review_assignments").Single()[0])==0,"nguồn còn phân công");
        if(FixtureRows(source,sourceTx,"SELECT name FROM sqlite_master WHERE type='table' AND name='duplicate_checks'").Count>0)
            AssertFixture(Convert.ToInt64(FixtureRows(source,sourceTx,"SELECT count(*) FROM duplicate_checks").Single()[0])==0,"nguồn có lịch sử xác minh trùng");
        var schedule=FixtureRows(source,sourceTx,"SELECT name FROM sqlite_master WHERE type='table' AND name='admission_intakes'").Count==0
            ? null : FixtureRows(source,sourceTx,"SELECT id,title,opens,closes,enabled,revision FROM admission_intakes");
        if(schedule is not null)
            AssertFixture(schedule.Count==1 && Convert.ToInt32(schedule[0][0])==0,"fixture nghiệm thu chỉ hỗ trợ đợt mặc định, không nhập thiếu đợt");
        // Older fixtures predate the simulation. Reject a partial set instead of losing choices.
        int selectionTables=FixtureRows(source,sourceTx,
            "SELECT name FROM sqlite_master WHERE type='table' AND name IN ('selection_rules','selection_tracks','selection_choices')").Count;
        AssertFixture(selectionTables is 0 or 3,"thiếu một phần bảng xét tuyển");
        int roundTables=FixtureRows(source,sourceTx,
            "SELECT name FROM sqlite_master WHERE type='table' AND name IN ('selection_runs','selection_notices')").Count;
        AssertFixture(roundTables==0 || (roundTables==2 && selectionTables==3),"thiếu bảng công bố");
        var sourceRows=new List<object[]>[FixtureTables.Length];
        for(int i=0;i<FixtureTables.Length;i++)
        {
            var table=FixtureTables[i];
            if(roundTables==0 && (table.Name is "selection_runs" or "selection_notices"))
            { sourceRows[i]=new();continue; }
            if(selectionTables==0 && table.Name.StartsWith("selection_",StringComparison.Ordinal))
            { sourceRows[i]=new();continue; }
            if((table.Name is "review_basis" or "submission_receipts" or "appeal_cases" or "edit_history" or "review_policy" or "review_opinions") &&
                FixtureRows(source,sourceTx,$"SELECT name FROM sqlite_master WHERE type='table' AND name='{table.Name}'").Count==0)
            { sourceRows[i]=new();continue; }
            sourceRows[i]=FixtureRows(source,sourceTx,$"SELECT {Columns(table)} FROM [{table.Name}] ORDER BY {table.Order}");
        }
        AssertFixture(sourceRows[0].Count==1 && Convert.ToInt64(sourceRows[0][0][0])==1,"workspace");
        long version=Convert.ToInt64(sourceRows[0][0][1]);
        string snapshot=(string)sourceRows[0][0][2];var ws=AdmissionWorkspace.Restore(snapshot);
        AssertFixture(version>=1 && ws.CheckInvariant(),"Core invariant");
        AssertFixture(sourceRows[1].Count<=500 && sourceRows[3].Count<=MaxDocuments &&
            sourceRows[3].Sum(r=>((byte[])r[7]).LongLength)<=MaxTotalBytes,"quota");
        foreach(var row in sourceRows[1])
        {
            string id=(string)row[0],phone=(string)row[1],hash=(string)row[2];
            AssertFixture(id.StartsWith("WEB-",StringComparison.Ordinal) && RegistrationRules.IsDemoPhone(phone) &&
                hash.Length==64 && hash.All(Uri.IsHexDigit),"grant metadata");
            var app=ws.Find(id);AssertFixture(app is null || app.Registration?.Phone==phone,"grant/phiếu");
        }
        foreach(var row in sourceRows[2])
        {
            string id=(string)row[0];int rev=Convert.ToInt32(row[1]);var app=ws.Find(id);
            var draft=JsonSerializer.Deserialize<CandidateDraft>((string)row[5])??throw new InvalidDataException("Nháp rỗng.");
            ValidateDraft(draft);
            AssertFixture(rev==(app?.Revision??0) && (app is null || app.Status==FileStatus.NeedsCorrection) &&
                DateTimeOffset.Parse((string)row[4],CultureInfo.InvariantCulture)>DateTimeOffset.UtcNow,"nháp hết hạn hoặc sai revision");
        }
        foreach(var row in sourceRows[3])
        {
            var app=ws.Find((string)row[1]);int rev=Convert.ToInt32(row[2]);var bytes=(byte[])row[7];
            AssertFixture(app is not null && rev>=1 && rev<=app.Revision && bytes.Length is >0 and <=MaxDocumentBytes &&
                Kinds.Contains((string)row[3]) && MimeFor((string)row[4],bytes)==(string)row[5],"document/revision");
        }
        foreach(var row in sourceRows[5])
        {
            var app=ws.Find((string)row[1]);int rev=Convert.ToInt32(row[2]);
            AssertFixture(app is not null && rev>=1 && rev<=app.Revision,"activity/revision");
        }

        using var target=Open();using var tx=BeginStore(target);
        // Any existing table, even a seeded demo workspace, is a hard stop. No overwrite.
        using(var check=Command(target,tx,"SELECT COUNT_BIG(*) FROM sys.tables WHERE is_ms_shipped=0"))
            if((long)check.ExecuteScalar()! !=0)throw new InvalidOperationException("Đích không trống; không được ghi đè.");
        Execute(target,tx,SqlServerSchema);
        EnsureDirectory(target,tx,true);
        EnsureAssignments(target,tx);
        EnsureWaiters(target,tx);
        EnsureApproval(target,tx);
        EnsureAppeals(target,tx);
        EnsureRecovery(target,tx);
        EnsureDuplicateChecks(target,tx);
        EnsureSelection(target,tx);
        EnsureRounds(target,tx);
        if(schedule is not null)
        {
            var r=schedule[0];
            Execute(target,tx,"UPDATE admission_intakes SET title=$n,opens=$a,closes=$b,enabled=$e,revision=$v WHERE id=0",
                ("$n",r[1]),("$a",r[2]),("$b",r[3]),("$e",r[4]),("$v",r[5]));
        }
        for(int i=0;i<FixtureTables.Length;i++)
        {
            var table=FixtureTables[i];string cols=Columns(table);
            if(table.Identity)Execute(target,tx,$"SET IDENTITY_INSERT dbo.[{table.Name}] ON");
            var parameters=Enumerable.Range(0,table.Columns.Length).Select(j=>"$p"+j).ToArray();
            foreach(var row in sourceRows[i])
                Execute(target,tx,$"INSERT INTO dbo.[{table.Name}]({cols}) VALUES({string.Join(",",parameters)})",
                    parameters.Select((p,j)=>(p,row[j])).ToArray());
            if(table.Identity)Execute(target,tx,$"SET IDENTITY_INSERT dbo.[{table.Name}] OFF");
            var copied=FixtureRows(target,tx,$"SELECT {cols} FROM dbo.[{table.Name}] ORDER BY {table.Order}");
            AssertFixture(copied.Count==sourceRows[i].Count && copied.Zip(sourceRows[i]).All(pair=>
                pair.First.Zip(pair.Second).All(cell=>EqualFixtureValue(cell.First,cell.Second))),"đọc lại từng cột "+table.Name);
        }
        if(HasLegacyRanking(snapshot))
        {
            UpgradeRanking(target,tx,snapshot,ws,false);
            snapshot=ws.SnapshotJson();
        }
        UpgradeRelational(target,tx,ws);
        var saved=ReadWorkspace(target,tx);
        AssertFixture(saved.Version==version && EqualJson(saved.Workspace.SnapshotJson(),snapshot),"snapshot và quan hệ");
        if(injectFailure)throw new ImportFixtureFailure();
        tx.Commit();
        sourceTx.Commit(); // source was read-only throughout; no changes to the SQLite file.
    }
}
