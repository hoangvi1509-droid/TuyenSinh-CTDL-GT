using System.Security.Claims;
using System.Security.Cryptography;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using System.Text;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record ReviewHold(string ApplicantId, int Revision, string Officer, DateTimeOffset Until);
public sealed record ReviewTicket(ReviewHold Hold, string Token);
public sealed record ReviewActivity(long Id, string ApplicantId, int Revision, string Officer, string Action, DateTimeOffset Time);
public sealed record StaffReviewView(StoredWorkspace Saved, ReviewHold? Hold, bool OwnsHold, List<ReviewActivity> Activity)
{
    public ReviewHold[] Active {get;init;}=[];
    public string? NextId {get;init;}
    public string Leader {get;init;}="";
    public string ReturnReason {get;init;}="";
}
public sealed record StaffReviewResult(StoredWorkspace Saved, Applicant Applicant)
{
    public bool AwaitingLead {get;init;}
}

/// <summary>Server-side authorization; a ticket belongs to one authenticated session AND one circuit/tab.</summary>
public sealed class StaffReviewWorkflow(SqliteWorkspaceStore store, DemoAccounts accounts)
{
    private (string Officer,string Session) Actor(ClaimsPrincipal user)
    {
        accounts.RequireIntake(user,store.IntakeId);
        accounts.RequireStaff(user);
        return (user.FindFirstValue(ClaimTypes.NameIdentifier)!,user.FindFirstValue(AdmissionRoles.SessionClaim)!);
    }
    public StaffReviewView Load(ClaimsPrincipal user,string? token=null)
    { var a=Actor(user);return store.LoadStaffReview(a.Officer,a.Session,token); }
    public ReviewTicket Claim(ClaimsPrincipal user,long version,string id,int revision)
    { var a=Actor(user);return store.ClaimReview(a.Officer,a.Session,version,id,revision); }
    public ReviewTicket ClaimNext(ClaimsPrincipal user)
    { var a=Actor(user);return store.ClaimReview(a.Officer,a.Session,null,null,null); }
    public void SaveWork(ClaimsPrincipal user,string token,string handle,ReviewWork draft)
    {var a=Actor(user);store.StoreReviewDraft(a.Officer,a.Session,token,handle,draft);}
    public ResumedReview? Resume(ClaimsPrincipal user,string handle,string next)
    {var a=Actor(user);return store.RestoreWork(a.Officer,a.Session,handle,next);}
    public ReviewTicket Renew(ClaimsPrincipal user,string token)
    { var a=Actor(user);return store.RenewReview(a.Officer,a.Session,token); }
    public void Release(ClaimsPrincipal user,string token)
    { var a=Actor(user);store.ReleaseReview(a.Officer,a.Session,token); }
    public ExtendedEvidence PracticeEvidence(ClaimsPrincipal user,long version,string token,string id,int revision)
    { var a=Actor(user);return store.LoadPracticeEvidence(a.Officer,a.Session,version,token,id,revision); }
    public StaffReviewResult Complete(ClaimsPrincipal user,long version,string token,string id,int revision,ReviewDocuments? evidence,string? note,bool practiceLoaded=false,IReadOnlyList<ReviewBasis>? basis=null)
    { var a=Actor(user);return store.CompleteReview(a.Officer,a.Session,version,token,id,revision,evidence,note,practiceLoaded,basis); }
}

public sealed partial class SqliteWorkspaceStore
{
    public static readonly TimeSpan ReviewHoldDuration=TimeSpan.FromMinutes(5);
    private sealed record Lease(ReviewHold Hold,string Session,string Token,long MinimumVersion);

    private void EnsureAssignments(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.review_assignments',N'U') IS NULL
                CREATE TABLE dbo.review_assignments(
                    applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,revision int NOT NULL,
                    officer nvarchar(64) NOT NULL UNIQUE,session_id nvarchar(64) NOT NULL,token nvarchar(64) NOT NULL UNIQUE,
                    until_utc bigint NOT NULL,min_version bigint NOT NULL);
            """:"""
            CREATE TABLE IF NOT EXISTS review_assignments(
                applicant_id TEXT PRIMARY KEY,revision INTEGER NOT NULL,officer TEXT NOT NULL UNIQUE,
                session_id TEXT NOT NULL,token TEXT NOT NULL UNIQUE,until_utc INTEGER NOT NULL,min_version INTEGER NOT NULL);
            """);
        // Transfer the legacy one-row lease atomically. Old fixtures may have no assignment.
        Execute(c,t,"""
            INSERT INTO review_assignments(applicant_id,revision,officer,session_id,token,until_utc,min_version)
            SELECT applicant_id,revision,officer,session_id,token,until_utc,(SELECT version FROM workspace WHERE id=1) FROM review_hold;
            DELETE FROM review_hold;
            """);
    }
    private static List<Lease> Leases(DbConnection c,DbTransaction t)
    {
        using var cmd=Command(c,t,"SELECT applicant_id,revision,officer,session_id,token,until_utc,min_version FROM review_assignments ORDER BY officer");
        using var r=cmd.ExecuteReader();
        var leases=new List<Lease>();
        while(r.Read())leases.Add(new(new(r.GetString(0),r.GetInt32(1),r.GetString(2),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(5))),r.GetString(3),r.GetString(4),r.GetInt64(6)));
        return leases;
    }

    private static StoredWorkspace ReadWorkspace(DbConnection c,DbTransaction t)
    {
        long version;string snapshot;
        using(var cmd=Command(c,t,"SELECT version,snapshot FROM workspace WHERE id=1"))
        using(var r=cmd.ExecuteReader())
        {
            if(!r.Read())throw new InvalidOperationException("Kho chưa được khởi tạo.");
            version=r.GetInt64(0);snapshot=r.GetString(1);
        }
        return new(version,c is SqlConnection?ReadRelational(c,t,snapshot):AdmissionWorkspace.Restore(snapshot));
    }
    private static bool Pending(AdmissionWorkspace ws,ReviewHold hold)
        =>ws.Find(hold.ApplicantId) is {Status:FileStatus.Pending} a && a.Revision==hold.Revision;

    private static string? NextFree(DbConnection c,DbTransaction t,AdmissionWorkspace ws,List<Lease> active)
    {
        var waiting=Proposals(c,t).Select(x=>x.Code).ToHashSet(StringComparer.Ordinal);
        foreach(var id in ws.Pending())
            if(!waiting.Contains(id) && !active.Exists(l=>l.Hold.ApplicantId==id))return id;
        return null;
    }
    private bool Owns(Lease lease,string officer,string session,string? token)
        => token is not null && lease.Token==LeaseValue(token) && lease.Session==LeaseValue(session) && lease.Hold.Officer==officer;
    private static void Activity(DbConnection c,DbTransaction t,ReviewHold hold,string action,DateTimeOffset now)
    {
        using var cmd=Command(c,t,"INSERT INTO review_activity(applicant_id,revision,officer,action,utc) VALUES($i,$r,$o,$a,$u)",
            ("$i",hold.ApplicantId),("$r",hold.Revision),("$o",hold.Officer),("$a",action),("$u",now.ToUnixTimeSeconds()));
        cmd.ExecuteNonQuery();
    }
    private static void RemoveLease(DbConnection c,DbTransaction t,Lease lease)
        => Execute(c,t,"DELETE FROM review_assignments WHERE applicant_id=$i AND token=$k",("$i",lease.Hold.ApplicantId),("$k",lease.Token));
    private static List<Lease> ActiveAssignments(DbConnection c,DbTransaction t,AdmissionWorkspace ws,DateTimeOffset now)
    {
        var active=new List<Lease>();
        foreach(var lease in Leases(c,t))
        {
            if(lease.Hold.Until>now && Pending(ws,lease.Hold))active.Add(lease);
            else
            {
                Activity(c,t,lease.Hold,"Hết hạn / không còn hiệu lực",now);
                RemoveLease(c,t,lease);
            }
        }
        return active;
    }
    private Lease RequireLease(DbConnection c,DbTransaction t,string officer,string session,string token,DateTimeOffset now)
    {
        RequireGrantForOfficer(c,t,officer);
        return Leases(c,t).Find(x=>x.Hold.Until>now && Owns(x,officer,session,token))
            ??throw new InvalidOperationException("Bạn không còn quyền giữ hồ sơ. Cập nhật phân công trước khi tiếp tục.");
    }
    internal StaffReviewView LoadStaffReview(string officer,string session,string? token)
    {
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        RequireGrantForOfficer(c,t,officer);
        var saved=ReadWorkspace(c,t);
        var active=ActiveAssignments(c,t,saved.Workspace,reviewClock.GetUtcNow());
        var mine=active.Find(l=>Owns(l,officer,session,token));
        var activity=new List<ReviewActivity>();
        using(var cmd=Command(c,t,sqlServer?"SELECT TOP(20) id,applicant_id,revision,officer,action,utc FROM review_activity ORDER BY id DESC":"SELECT id,applicant_id,revision,officer,action,utc FROM review_activity ORDER BY id DESC LIMIT 20"))
        using(var r=cmd.ExecuteReader())
            while(r.Read())activity.Add(new(r.GetInt64(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetString(4),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(5))));
        var leader=Policy(c,t).Lead;
        var next=leader==officer || active.Exists(x=>x.Hold.Officer==officer)?null:NextFree(c,t,saved.Workspace,active);
        var reason=mine is null?"":ReturnNote(c,t,mine.Hold.ApplicantId,mine.Hold.Revision);
        t.Commit();
        return new(saved,mine?.Hold,mine is not null,activity)
        {
            Active=active.Select(x=>x.Hold).ToArray(),
            Leader=leader,ReturnReason=reason,NextId=next
        };
    }
    internal ReviewTicket ClaimReview(string officer,string session,long? version,string? requested,int? revision)
    {
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        RequireGrantForOfficer(c,t,officer);
        var saved=ReadWorkspace(c,t);
        var ws=saved.Workspace;
        var now=reviewClock.GetUtcNow();
        var active=ActiveAssignments(c,t,ws,now);
        if(active.Exists(l=>l.Hold.Officer==officer))
            throw new InvalidOperationException("Bạn đã nhận một hồ sơ. Về đúng tab đã nhận để xử lý hoặc chờ hết hạn.");
        if(Policy(c,t).Lead==officer)throw new InvalidOperationException("Trưởng ban chỉ duyệt cấp hai trong đợt này.");
        string id=NextFree(c,t,ws,active)??throw new InvalidOperationException("Hiện không có hồ sơ trống. Hãy cập nhật phân công sau.");
        var current=ws.Find(id)!;
        if(version.HasValue && (version.Value!=saved.Version || requested!=id || current.Revision!=revision))
            throw new InvalidOperationException("Hồ sơ trống đầu tiên đã thay đổi. Hãy cập nhật phân công.");
        var ticket=Assign(c,t,saved,officer,session,current,now);
        t.Commit();return ticket;
    }
    private ReviewTicket Assign(DbConnection c,DbTransaction t,StoredWorkspace saved,string officer,string session,Applicant current,DateTimeOffset now)
    {
        var id=current.Id;
        Execute(c,t,"DELETE FROM review_waiters WHERE officer=$o",("$o",officer));
        string token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var hold=new ReviewHold(id,current.Revision,officer,DateTimeOffset.FromUnixTimeSeconds(now.Add(ReviewHoldDuration).ToUnixTimeSeconds()));
        Execute(c,t,"INSERT INTO review_assignments(applicant_id,revision,officer,session_id,token,until_utc,min_version) VALUES($i,$r,$o,$s,$t,$u,$v)",
            ("$i",id),("$r",current.Revision),("$o",officer),("$s",LeaseValue(session)),("$t",LeaseValue(token)),("$u",hold.Until.ToUnixTimeSeconds()),("$v",saved.Version));
        Activity(c,t,hold,"Nhận xử lý",now);return new(hold,token);
    }
    internal ReviewTicket RenewReview(string officer,string session,string token)
    {
        using var c=Open();using var t=BeginStore(c);var now=reviewClock.GetUtcNow();
        var lease=RequireLease(c,t,officer,session,token,now);
        if(!Pending(ReadWorkspace(c,t).Workspace,lease.Hold))throw new InvalidOperationException("Hồ sơ đã thay đổi.");
        var hold=lease.Hold with {Until=DateTimeOffset.FromUnixTimeSeconds(now.Add(ReviewHoldDuration).ToUnixTimeSeconds())};
        using(var cmd=Command(c,t,"UPDATE review_assignments SET until_utc=$u WHERE token=$k",("$u",hold.Until.ToUnixTimeSeconds()),("$k",lease.Token)))cmd.ExecuteNonQuery();
        Activity(c,t,hold,"Gia hạn",now);t.Commit();return new(hold,token);
    }
    internal void ReleaseReview(string officer,string session,string token)
    {
        using var c=Open();using var t=BeginStore(c);var now=reviewClock.GetUtcNow();
        var lease=RequireLease(c,t,officer,session,token,now);
        Activity(c,t,lease.Hold,"Nhả hồ sơ",now);RemoveLease(c,t,lease);t.Commit();
    }
    internal StaffReviewResult CompleteReview(string officer,string session,long version,string token,string id,int revision,ReviewDocuments? evidence,string? note,bool practiceLoaded=false,IReadOnlyList<ReviewBasis>? basis=null)
    {
        using var c=Open();using var t=BeginStore(c);var now=reviewClock.GetUtcNow();
        var lease=RequireLease(c,t,officer,session,token,now);
        var saved=ReadWorkspace(c,t);
        var ws=saved.Workspace;
        if(version<lease.MinimumVersion || version>saved.Version)
            throw new InvalidOperationException("Kho đã được sửa. Cập nhật phân công rồi kiểm tra lại.");
        if(lease.Hold.ApplicantId!=id || lease.Hold.Revision!=revision || !Pending(ws,lease.Hold))
            throw new InvalidOperationException("Phiếu không khớp với hồ sơ đã nhận.");
        if(practiceLoaded)RequirePracticePack(c,t,ws.Find(id)!);
        if(Policy(c,t).Lead.Length!=0)
        {
            var draft=AdmissionWorkspace.Restore(ws.SnapshotJson());
            var proposed=draft.ReviewAssigned(id,evidence,note);
            return Propose(c,t,lease,saved,proposed,draft.ReviewHistory(id)[^1],practiceLoaded,basis,now);
        }
        var result=ws.ReviewAssigned(id,evidence,note);
        if(basis is {Count:>0})SaveBasis(c,t,ws.ReviewHistory(id)[^1],basis);
        if(!ws.CheckInvariant())throw new InvalidOperationException("Kết quả vi phạm bất biến.");
        string snapshot=ws.SnapshotJson();_=AdmissionWorkspace.Restore(snapshot);
        using(var cmd=Command(c,t,"UPDATE workspace SET version=version+1,snapshot=$s WHERE id=1 AND version=$v",("$s",snapshot),("$v",saved.Version)))
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Xung đột phiên bản.");
        if(sqlServer)WriteRelational(c,t,ws,false);
        FinishAppeal(c,t,ws.ReviewHistory(id)[^1],now);
        Activity(c,t,lease.Hold,"Ghi kết quả: "+Labels.Status(result.Status),now);
        RemoveLease(c,t,lease);t.Commit();
        notices.Changed(IntakeId,id);
        return new(new(checked(saved.Version+1),ws),result);
    }
    // Only review commits can advance the shared version without a refresh of another review.
    private void ProtectAssignments(DbConnection c,DbTransaction t,AdmissionWorkspace previous,AdmissionWorkspace next,long version)
    {
        foreach(var proposal in Proposals(c,t))
        {
            if(System.Text.Json.JsonSerializer.Serialize(previous.Find(proposal.Code))!=System.Text.Json.JsonSerializer.Serialize(next.Find(proposal.Code)))
                throw new InvalidOperationException("Hồ sơ đang chờ duyệt cấp hai. Trả đề xuất trước khi sửa hoặc lưu trữ.");
        }
        foreach(var row in ActiveAssignments(c,t,previous,reviewClock.GetUtcNow()))
        {
            var id=row.Hold.ApplicantId;
            if(!Pending(next,row.Hold) || System.Text.Json.JsonSerializer.Serialize(previous.Find(id))!=System.Text.Json.JsonSerializer.Serialize(next.Find(id)))
                throw new InvalidOperationException("Hồ sơ "+id+" đang được giữ. Nhả hồ sơ hoặc chờ hết hạn trước khi sửa.");
        }
        Execute(c,t,"UPDATE review_assignments SET min_version=$v",("$v",version));
    }
}
