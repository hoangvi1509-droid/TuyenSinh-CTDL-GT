using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record RunInfo(long Id,long Plan,long Workspace,int Placed,int Total,string Creator,DateTimeOffset At,int Stage)
{
    public string Label=>Stage switch {2=>"Đã công bố",1=>"Đã duyệt",_=>"Bản lưu"};
}
public sealed record RoundBoard(RunInfo[] Runs,SeatDecision[] Decisions)
{
    public RunInfo? Published=>Runs.SingleOrDefault(x=>x.Stage==2);
}

public sealed partial class SqliteWorkspaceStore
{
    private void EnsureRounds(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.selection_runs',N'U') IS NULL
              CREATE TABLE dbo.selection_runs(seq bigint IDENTITY(1,1) PRIMARY KEY,plan_rev bigint NOT NULL,store_rev bigint NOT NULL,
                placed int NOT NULL,total int NOT NULL,creator nvarchar(128) NOT NULL,created_ms bigint NOT NULL,
                stage int NOT NULL CHECK(stage BETWEEN 0 AND 2),payload nvarchar(max) NOT NULL CHECK(ISJSON(payload)=1));
            IF OBJECT_ID(N'dbo.selection_notices',N'U') IS NULL
              CREATE TABLE dbo.selection_notices(applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                run_id bigint NOT NULL REFERENCES dbo.selection_runs(seq),payload nvarchar(max) NOT NULL CHECK(ISJSON(payload)=1));
            """:"""
            CREATE TABLE IF NOT EXISTS selection_runs(seq INTEGER PRIMARY KEY AUTOINCREMENT,plan_rev INTEGER NOT NULL,store_rev INTEGER NOT NULL,
                placed INTEGER NOT NULL,total INTEGER NOT NULL,creator TEXT NOT NULL,created_ms INTEGER NOT NULL,
                stage INTEGER NOT NULL CHECK(stage BETWEEN 0 AND 2),payload TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS selection_notices(applicant_id TEXT PRIMARY KEY,
                run_id INTEGER NOT NULL REFERENCES selection_runs(seq),payload TEXT NOT NULL);
            """);
    }

    private static void BeforePublication(DbConnection c,DbTransaction t)
    {
        using var cmd=Command(c,t,"SELECT COUNT(*) FROM selection_runs WHERE stage=2");
        if(Convert.ToInt32(cmd.ExecuteScalar())!=0)
            throw new InvalidOperationException("Đợt đã công bố. Tạo đợt khác để thay đổi cấu hình.");
    }

    private static SelectionRun ReadArchive(DbConnection c,DbTransaction t,long id,int? stage=null)
    {
        using var cmd=Command(c,t,"SELECT stage,payload FROM selection_runs WHERE seq=$id",("$id",id));
        using var reader=cmd.ExecuteReader();
        if(!reader.Read() || (stage.HasValue && reader.GetInt32(0)!=stage))
            throw new InvalidOperationException("Lần xét đã thay đổi. Hãy tải lại lịch sử.");
        return JsonSerializer.Deserialize<SelectionRun>(reader.GetString(1))??throw new InvalidOperationException("Bản lưu trống.");
    }

    private static SeatDecision[] NoticeRows(DbConnection c,DbTransaction t,string? own=null)
    {
        const string sql="SELECT payload FROM selection_notices";
        using var cmd=own==null?Command(c,t,sql):Command(c,t,sql+" WHERE applicant_id=$i",("$i",own));
        using var reader=cmd.ExecuteReader();
        var rows=new List<SeatDecision>();
        while(reader.Read())rows.Add(JsonSerializer.Deserialize<SeatDecision>(reader.GetString(0))
            ??throw new InvalidOperationException("Kết quả trống."));
        return rows.ToArray();
    }

    public RoundBoard RoundHistory(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        string code=StaffCode(actor,accounts);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrantForOfficer(c,t,code);
        var rows=new List<RunInfo>();
        using(var cmd=Command(c,t,"SELECT seq,plan_rev,store_rev,placed,total,creator,created_ms,stage FROM selection_runs ORDER BY seq DESC"))
        using(var r=cmd.ExecuteReader())
            while(r.Read())rows.Add(new(r.GetInt64(0),r.GetInt64(1),r.GetInt64(2),r.GetInt32(3),r.GetInt32(4),r.GetString(5),
                DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(6)),r.GetInt32(7)));
        var seats=NoticeRows(c,t);
        t.Commit();
        accounts.RequireStaff(actor);
        return new(rows.ToArray(),seats.OrderBy(x=>x.Original.Rank??int.MaxValue).ToArray());
    }

    public SelectionRun LoadRound(ClaimsPrincipal actor,DemoAccounts accounts,long id)
    {
        string code=StaffCode(actor,accounts);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrantForOfficer(c,t,code);
        var run=ReadArchive(c,t,id);
        t.Commit();
        return run;
    }

    // Rebuild inside the writer transaction. Preferences have their own version and can change
    // without a workspace write. Never publish a result supplied by the browser.
    private static StoredWorkspace ValidateRound(DbConnection c,DbTransaction t,SelectionRun expected,bool requireLock)
    {
        var saved=ReadWorkspace(c,t);
        var plan=ReadPlan(c,t);
        if(requireLock && !plan.Locked)throw new InvalidOperationException("Khóa nguyện vọng, lưu cấu hình rồi chạy và lưu lại lần xét.");
        if(plan.Version==0 || saved.Version!=expected.StoreVersion || plan.Version!=expected.Plan.Version ||
           JsonSerializer.Serialize(plan)!=JsonSerializer.Serialize(expected.Plan))
            throw new InvalidOperationException("Kho hoặc cấu hình đã đổi. Chạy lại mô phỏng.");
        var result=AdmissionSimulation.Run(plan,saved.Workspace.All(),ReadChoices(c,t));
        if(JsonSerializer.Serialize(result)!=JsonSerializer.Serialize(expected.Result))
            throw new InvalidOperationException("Kết quả đã thay đổi. Chạy lại mô phỏng.");
        return saved;
    }

    public long SaveRound(ClaimsPrincipal actor,DemoAccounts accounts,SelectionRun run)
    {
        string code=StaffCode(actor,accounts);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        RequireGrantForOfficer(c,t,code);BeforePublication(c,t);
        ValidateRound(c,t,run,false);
        var at=reviewClock.GetUtcNow();
        using var cmd=Command(c,t,"INSERT INTO selection_runs(plan_rev,store_rev,placed,total,creator,created_ms,stage,payload) "+
            "VALUES($p,$s,$n,$a,$c,$m,0,$j); "+(sqlServer?"SELECT CAST(SCOPE_IDENTITY() AS bigint);":"SELECT last_insert_rowid();"),
            ("$p",run.Plan.Version),("$s",run.StoreVersion),("$n",run.Result.Placed),("$a",run.Result.Rows.Length),
            ("$c",code),("$m",at.ToUnixTimeMilliseconds()),("$j",JsonSerializer.Serialize(run)));
        long id=Convert.ToInt64(cmd.ExecuteScalar());
        AuditIntake(c,t,IntakeId,code,"Lưu lần xét mẫu","#"+id);
        accounts.RequireStaff(actor);
        t.Commit();return id;
    }

    public void AdvanceRound(ClaimsPrincipal actor,DemoAccounts accounts,long id,bool publish)
    {
        accounts.RequireIntake(actor,IntakeId);accounts.RequireAdmin(actor);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        BeforePublication(c,t);
        var run=ReadArchive(c,t,id,publish?1:0);
        var saved=ValidateRound(c,t,run,true);
        if(run.Result.Rows.Length==0)throw new InvalidOperationException("Đợt chưa có hồ sơ.");
        if(publish)
        {
            var now=reviewClock.GetUtcNow();
            foreach(var group in run.Result.Rows.Chunk(250))
            {
                var args=new List<(string,object)>{("$id",id)};
                var values=new List<string>();
                for(int i=0;i<group.Length;i++)
                {
                    var row=group[i];
                    var seat=AdmissionRounds.Publish(id,run.Plan,row,saved.Workspace.Find(row.Id)!,now);
                    args.Add(("$a"+i,row.Id));args.Add(("$v"+i,JsonSerializer.Serialize(seat)));
                    values.Add($"($a{i},$id,$v{i})");
                }
                Execute(c,t,"INSERT INTO selection_notices(applicant_id,run_id,payload) VALUES "+string.Join(",",values),args.ToArray());
            }
        }
        Execute(c,t,"UPDATE selection_runs SET stage=$s WHERE seq=$id",("$s",publish?2:1),("$id",id));
        AuditIntake(c,t,IntakeId,actor.Identity!.Name!,publish?"Công bố kết quả mẫu":"Duyệt kết quả mẫu","#"+id);
        accounts.RequireAdmin(actor);
        t.Commit();
    }

    public SeatDecision? MyDecision(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        accounts.RequireIntake(actor,IntakeId);var own=accounts.RequireCandidate(actor);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrant(c,t,own);
        var result=NoticeRows(c,t,own.ApplicantId).SingleOrDefault();
        t.Commit();accounts.RequireCandidate(actor);
        return result;
    }

    private static void UpdateSeat(DbConnection c,DbTransaction t,SeatDecision seat)
    {
        using var cmd=Command(c,t,"UPDATE selection_notices SET payload=$v WHERE applicant_id=$i AND run_id=$r",
            ("$v",JsonSerializer.Serialize(seat)),("$i",seat.Original.Id),("$r",seat.RunId));
        if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Kết quả không còn hiệu lực.");
    }
    private static void RequireCurrentSeat(AdmissionWorkspace ws,SeatDecision d)
    {
        var a=ws.Find(d.Original.Id);
        if(a is null || a.Status!=FileStatus.Verified || a.Revision!=d.Revision || a.RankingTotal!=d.Original.Points)
            throw new InvalidOperationException("Hồ sơ đã thay đổi sau công bố. Cần cán bộ kiểm tra.");
    }
    public SeatDecision ReplyToSeat(ClaimsPrincipal actor,DemoAccounts accounts,long run,int round,bool accept)
    {
        accounts.RequireIntake(actor,IntakeId);var own=accounts.RequireCandidate(actor);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        RequireGrant(c,t,own);
        var seat=NoticeRows(c,t,own.ApplicantId).SingleOrDefault();
        if(seat==null || seat.RunId!=run || seat.Round!=round)throw new InvalidOperationException("Hãy tải lại lời mời.");
        var answer=seat.Reply(accept,reviewClock.GetUtcNow());
        if(accept)RequireCurrentSeat(ReadWorkspace(c,t).Workspace,seat);
        UpdateSeat(c,t,answer);
        AuditIntake(c,t,IntakeId,"thí sinh",accept?"Xác nhận nhập học mẫu":"Từ chối nhập học mẫu",$"#{run} · {own.ApplicantId} · vòng {round}");
        accounts.RequireCandidate(actor);
        t.Commit();return answer;
    }

    public int OfferVacancies(ClaimsPrincipal actor,DemoAccounts accounts,long run)
    {
        accounts.RequireIntake(actor,IntakeId);accounts.RequireAdmin(actor);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        var saved=ReadArchive(c,t,run,2);
        var all=NoticeRows(c,t);
        if(all.Length!=saved.Result.Rows.Length || all.Any(x=>x.RunId!=run))
            throw new InvalidOperationException("Danh sách công bố không khớp.");
        var added=AdmissionRounds.Supplement(saved.Plan,all,reviewClock.GetUtcNow());
        if(added.Length>0)
        {
            var ws=ReadWorkspace(c,t).Workspace;
            foreach(var seat in added){RequireCurrentSeat(ws,seat);UpdateSeat(c,t,seat);}
            AuditIntake(c,t,IntakeId,actor.Identity!.Name!,"Xét bổ sung mẫu",$"#{run} · {added.Length} lời mời");
        }
        accounts.RequireAdmin(actor);
        t.Commit();return added.Length;
    }
}
