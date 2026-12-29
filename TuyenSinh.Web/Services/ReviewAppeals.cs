using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using TuyenSinh.Core;
namespace TuyenSinh.Web.Services;

public enum AppealStep { Open, Assigned, Requeued, Confirmed, Reviewed, Superseded }
public enum AppealAction { Take, Confirm, Recheck }

public sealed record ReviewAppeal(string Code,int Revision,long Round,string Reason,long Opened,AppealStep Step,
    string Officer,long Taken,string Response,long Decided,long FinalRound,long Finished)
{
    public string Caption=>Step switch
    {
        AppealStep.Open=>"Chờ tiếp nhận",AppealStep.Assigned=>"Đang xem xét",
        AppealStep.Requeued=>"Đã chuyển phúc tra",AppealStep.Confirmed=>"Giữ kết quả",
        AppealStep.Reviewed=>"Đã thẩm định lại",_=>"Hồ sơ đã thay đổi"
    };
}
public sealed record AppealDetails(ReviewAppeal[] Cases,FormEdits[] Edits);

public sealed partial class SqliteWorkspaceStore
{
    private void EnsureAppeals(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.appeal_cases',N'U') IS NULL
            CREATE TABLE dbo.appeal_cases(
                applicant_id nvarchar(64) NOT NULL,revision int NOT NULL,round_seq bigint NOT NULL,
                reason nvarchar(500) NOT NULL,opened bigint NOT NULL,phase int NOT NULL,
                officer nvarchar(64) NOT NULL,taken bigint NOT NULL,response nvarchar(500) NOT NULL,
                decided bigint NOT NULL,final_seq bigint NOT NULL,finished bigint NOT NULL,
                PRIMARY KEY(applicant_id,round_seq));
            IF OBJECT_ID(N'dbo.edit_history',N'U') IS NULL
            CREATE TABLE dbo.edit_history(
                applicant_id nvarchar(64) NOT NULL,revision int NOT NULL,changed_utc bigint NOT NULL,
                actor_kind nvarchar(32) NOT NULL,changes_json nvarchar(max) NOT NULL,
                PRIMARY KEY(applicant_id,revision));
            """:"""
            CREATE TABLE IF NOT EXISTS appeal_cases(
                applicant_id TEXT NOT NULL,revision INTEGER NOT NULL,round_seq INTEGER NOT NULL,
                reason TEXT NOT NULL,opened INTEGER NOT NULL,phase INTEGER NOT NULL,
                officer TEXT NOT NULL,taken INTEGER NOT NULL,response TEXT NOT NULL,
                decided INTEGER NOT NULL,final_seq INTEGER NOT NULL,finished INTEGER NOT NULL,
                PRIMARY KEY(applicant_id,round_seq));
            CREATE TABLE IF NOT EXISTS edit_history(
                applicant_id TEXT NOT NULL,revision INTEGER NOT NULL,changed_utc INTEGER NOT NULL,
                actor_kind TEXT NOT NULL,changes_json TEXT NOT NULL,PRIMARY KEY(applicant_id,revision));
            """);
    }

    private void SaveEdits(DbConnection c,DbTransaction t,AdmissionWorkspace previous,AdmissionWorkspace next,bool candidate)
    {
        long now=reviewClock.GetUtcNow().ToUnixTimeSeconds();
        foreach(var a in next.All())
        {
            var old=previous.Find(a.Id);
            if(old is null)continue;
            if(a.Revision!=old.Revision && a.Registration is not null)
            {
                var diff=FormEdits.Compare(old,a);
                Execute(c,t,"INSERT INTO edit_history(applicant_id,revision,changed_utc,actor_kind,changes_json) VALUES($i,$r,$u,$a,$j)",
                    ("$i",a.Id),("$r",a.Revision),("$u",now),("$a",candidate?"Thí sinh":"Cán bộ"),("$j",JsonSerializer.Serialize(diff)));
            }
            if(a.Revision!=old.Revision || a.Status!=old.Status)
                Execute(c,t,"UPDATE appeal_cases SET phase=$p,finished=$u WHERE applicant_id=$i AND phase IN ($o,$a,$q)",
                    ("$p",(int)AppealStep.Superseded),("$u",now),("$i",a.Id),("$o",(int)AppealStep.Open),
                    ("$a",(int)AppealStep.Assigned),("$q",(int)AppealStep.Requeued));
        }
    }
    private static void FinishAppeal(DbConnection c,DbTransaction t,ReviewRound round,DateTimeOffset now)
        =>Execute(c,t,"UPDATE appeal_cases SET phase=$p,finished=$u,final_seq=$f WHERE applicant_id=$i AND revision=$r AND phase=$q AND round_seq<$f",
            ("$p",(int)AppealStep.Reviewed),("$u",now.ToUnixTimeSeconds()),("$f",round.Sequence),("$i",round.ApplicantId),
            ("$r",round.Revision),("$q",(int)AppealStep.Requeued));

    private static ReviewAppeal[] Cases(DbConnection c,DbTransaction t,string? id)
    {
        string sql="SELECT applicant_id,revision,round_seq,reason,opened,phase,officer,taken,response,decided,final_seq,finished FROM appeal_cases ";
        using var cmd=id is null?Command(c,t,sql+"WHERE phase IN (0,1,2) ORDER BY opened,round_seq"):
            Command(c,t,sql+"WHERE applicant_id=$i ORDER BY round_seq DESC",("$i",id));
        using var r=cmd.ExecuteReader();
        var rows=new List<ReviewAppeal>();
        while(r.Read())rows.Add(new(r.GetString(0),r.GetInt32(1),r.GetInt64(2),r.GetString(3),r.GetInt64(4),
            (AppealStep)r.GetInt32(5),r.GetString(6),r.GetInt64(7),r.GetString(8),r.GetInt64(9),r.GetInt64(10),r.GetInt64(11)));
        return rows.ToArray();
    }
    private string StaffCode(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        accounts.RequireIntake(actor,IntakeId);accounts.RequireStaff(actor);
        return actor.FindFirstValue(ClaimTypes.NameIdentifier)!;
    }
    public ReviewAppeal[] AppealInbox(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        string officer=StaffCode(actor,accounts);
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrantForOfficer(c,t,officer);
        var rows=Cases(c,t,null);t.Commit();return rows;
    }
    public AppealDetails AppealHistory(ClaimsPrincipal actor,DemoAccounts accounts,string id)
    {
        accounts.RequireIntake(actor,IntakeId);accounts.RequireDocument(actor,id);
        var own=actor.IsInRole(AdmissionRoles.Candidate)?accounts.RequireCandidate(actor):null;
        string? officer=own is null?StaffCode(actor,accounts):null;
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        if(own is null)RequireGrantForOfficer(c,t,officer!);else RequireGrant(c,t,own);
        var rows=Cases(c,t,id);
        if(own is not null)rows=rows.Select(row=>row with {Officer=""}).ToArray();
        var edits=new List<FormEdits>();
        using(var cmd=Command(c,t,"SELECT revision,changed_utc,actor_kind,changes_json FROM edit_history WHERE applicant_id=$i ORDER BY revision DESC",("$i",id)))
        using(var r=cmd.ExecuteReader())
            while(r.Read())edits.Add(new(r.GetInt32(0),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(1)),r.GetString(2),
                JsonSerializer.Deserialize<FieldEdit[]>(r.GetString(3))??[]));
        t.Commit();return new(rows,edits.ToArray());
    }

    private static string Explanation(string reason)
    {
        string text=(reason??"").Trim();
        if(text.Length is <10 or >500)throw new ArgumentException("Nhập từ 10 đến 500 ký tự, nêu rõ mục cần kiểm tra và căn cứ.");
        return text;
    }
    private static void RequireRound(AdmissionWorkspace ws,string id,int revision,long round)
    {
        var a=ws.Find(id);var last=ws.ReviewHistory(id).LastOrDefault();
        if(a?.Registration is null || a.Revision!=revision || a.Status is not(FileStatus.Verified or FileStatus.NeedsCorrection)
            || last is null || last.Sequence!=round || last.Revision!=revision || last.Outcome!=a.Status)
            throw new InvalidOperationException("Kết quả không còn hiện hành. Hãy cập nhật tiến độ.");
    }
    public void FileAppeal(ClaimsPrincipal actor,DemoAccounts accounts,int revision,long round,string reason)
    {
        accounts.RequireIntake(actor,IntakeId);var own=accounts.RequireCandidate(actor);
        reason=Explanation(reason);
        using var c=Open();using var t=BeginStore(c);
        RequireGrant(c,t,own);
        RequireRound(ReadWorkspace(c,t).Workspace,own.ApplicantId,revision,round);
        if(Cases(c,t,own.ApplicantId).Any(row=>row.Round==round))throw new InvalidOperationException("Đã có yêu cầu cho lần thẩm định này.");
        Execute(c,t,"""
            INSERT INTO appeal_cases(applicant_id,revision,round_seq,reason,opened,phase,officer,taken,response,decided,final_seq,finished)
            VALUES($i,$r,$s,$m,$u,0,'',0,'',0,0,0)
            """,("$i",own.ApplicantId),("$r",revision),("$s",round),("$m",reason),("$u",reviewClock.GetUtcNow().ToUnixTimeSeconds()));
        t.Commit();
    }

    public void HandleAppeal(ClaimsPrincipal actor,DemoAccounts accounts,string id,long round,AppealAction action,string note="")
    {
        var officer=StaffCode(actor,accounts);
        bool admin=accounts.IsAdmin(actor);
        using var c=Open();using var t=BeginStore(c);
        RequireGrantForOfficer(c,t,officer);
        var saved=ReadWorkspace(c,t);
        var row=Cases(c,t,id).SingleOrDefault(x=>x.Round==round)??throw new InvalidOperationException("Yêu cầu không tồn tại.");
        RequireRound(saved.Workspace,id,row.Revision,round);
        long now=reviewClock.GetUtcNow().ToUnixTimeSeconds();
        AppealStep next;
        if(action==AppealAction.Take)
        {
            if(row.Step!=AppealStep.Open && !(admin && row.Step==AppealStep.Assigned && row.Officer!=officer))
                throw new InvalidOperationException("Yêu cầu đã có người xử lý hoặc đã kết thúc.");
            next=AppealStep.Assigned;
        }
        else
        {
            if(row.Step!=AppealStep.Assigned || row.Officer!=officer)
                throw new InvalidOperationException("Chỉ cán bộ đang nhận yêu cầu được ghi quyết định.");
            note=Explanation(note);
            next=action switch
            {
                AppealAction.Confirm=>AppealStep.Confirmed,AppealAction.Recheck=>AppealStep.Requeued,
                _=>throw new ArgumentException("Quyết định không hợp lệ.")
            };
        }
        bool taking=next==AppealStep.Assigned;
        using(var update=Command(c,t,"""
            UPDATE appeal_cases SET phase=$p,officer=$o,taken=$t,response=$m,decided=$d,finished=$f
            WHERE applicant_id=$i AND round_seq=$s AND phase=$prev AND officer=$old
            """,("$p",(int)next),("$o",officer),("$t",taking?now:row.Taken),("$m",taking?"":note),
            ("$d",taking?0L:now),("$f",next==AppealStep.Confirmed?now:0L),("$i",id),("$s",round),
            ("$prev",(int)row.Step),("$old",row.Officer)))
            if(update.ExecuteNonQuery()!=1)throw new InvalidOperationException("Yêu cầu đã thay đổi. Tải lại trước khi tiếp tục.");
        if(next==AppealStep.Requeued)
        {
            var ws=saved.Workspace;
            ws.ReopenReview(id,row.Revision,round);
            if(!ws.CheckInvariant())throw new InvalidOperationException("Không thể cập nhật hàng chờ.");
            string snapshot=ws.SnapshotJson();_=AdmissionWorkspace.Restore(snapshot);
            using var write=Command(c,t,"UPDATE workspace SET version=version+1,snapshot=$s WHERE id=1 AND version=$v",
                ("$s",snapshot),("$v",saved.Version));
            if(write.ExecuteNonQuery()!=1)throw new InvalidOperationException("Dữ liệu đã thay đổi.");
            if(sqlServer)WriteRelational(c,t,ws,false);
        }
        Activity(c,t,new(id,row.Revision,officer,DateTimeOffset.FromUnixTimeSeconds(now)),
            next==AppealStep.Assigned?"Nhận yêu cầu xem lại":next==AppealStep.Confirmed?"Xem lại và giữ kết quả":"Chuyển phúc tra",
            DateTimeOffset.FromUnixTimeSeconds(now));
        t.Commit();
        notices.Changed(IntakeId,id);
    }
}
