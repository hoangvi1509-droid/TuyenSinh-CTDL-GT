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
public sealed record StaffReviewView(StoredWorkspace Saved, ReviewHold? Hold, bool OwnsHold, List<ReviewActivity> Activity);
public sealed record StaffReviewResult(StoredWorkspace Saved, Applicant Applicant);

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
    private sealed record Lease(ReviewHold Hold,string Session,string Token);

    private static Lease? ReadLease(DbConnection c,DbTransaction t)
    {
        using var cmd=Command(c,t,"SELECT applicant_id,revision,officer,session_id,token,until_utc FROM review_hold WHERE id=1");
        using var r=cmd.ExecuteReader();
        return r.Read()?new(new(r.GetString(0),r.GetInt32(1),r.GetString(2),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(5))),r.GetString(3),r.GetString(4)):null;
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
    private static bool MatchesHead(AdmissionWorkspace ws,string id,int revision)
    {
        var queue=ws.Pending();
        return queue.Length>0 && queue[0]==id && ws.Find(id)?.Revision==revision;
    }
    private bool Owns(Lease lease,string officer,string session,string? token)
        => token is not null && lease.Token==LeaseValue(token) && lease.Session==LeaseValue(session) && lease.Hold.Officer==officer;
    private static void Activity(DbConnection c,DbTransaction t,ReviewHold hold,string action,DateTimeOffset now)
    {
        using var cmd=Command(c,t,"INSERT INTO review_activity(applicant_id,revision,officer,action,utc) VALUES($i,$r,$o,$a,$u)",
            ("$i",hold.ApplicantId),("$r",hold.Revision),("$o",hold.Officer),("$a",action),("$u",now.ToUnixTimeSeconds()));
        cmd.ExecuteNonQuery();
    }
    private static void RemoveLease(DbConnection c,DbTransaction t)
    { using var cmd=Command(c,t,"DELETE FROM review_hold WHERE id=1");cmd.ExecuteNonQuery(); }
    private Lease RequireLease(DbConnection c,DbTransaction t,string officer,string session,string token,DateTimeOffset now)
    {
        var lease=ReadLease(c,t);
        if(lease is null || lease.Hold.Until<=now || !Owns(lease,officer,session,token))
            throw new InvalidOperationException("Bạn không còn quyền giữ hồ sơ. Nạp lại trạng thái và nhận hồ sơ trước khi tiếp tục.");
        return lease;
    }
    internal StaffReviewView LoadStaffReview(string officer,string session,string? token)
    {
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        var saved=ReadWorkspace(c,t);var lease=ReadLease(c,t);var now=reviewClock.GetUtcNow();
        if(lease is not null && (lease.Hold.Until<=now || !MatchesHead(saved.Workspace,lease.Hold.ApplicantId,lease.Hold.Revision)))lease=null;
        var activity=new List<ReviewActivity>();
        using(var cmd=Command(c,t,sqlServer?"SELECT TOP(20) id,applicant_id,revision,officer,action,utc FROM review_activity ORDER BY id DESC":"SELECT id,applicant_id,revision,officer,action,utc FROM review_activity ORDER BY id DESC LIMIT 20"))
        using(var r=cmd.ExecuteReader())
            while(r.Read())activity.Add(new(r.GetInt64(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetString(4),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(5))));
        t.Commit();return new(saved,lease?.Hold,lease is not null && Owns(lease,officer,session,token),activity);
    }
    internal ReviewTicket ClaimReview(string officer,string session,long version,string id,int revision)
    {
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        var ws=AdmissionWorkspace.Restore(RequireVersion(c,t,version));
        if(!MatchesHead(ws,id,revision))throw new InvalidOperationException("Hồ sơ không còn ở đầu FIFO hoặc đã đổi phiên bản.");
        var now=reviewClock.GetUtcNow();var old=ReadLease(c,t);
        if(old is not null)
        {
            if(old.Hold.Until>now && MatchesHead(ws,old.Hold.ApplicantId,old.Hold.Revision))
                throw new InvalidOperationException("Hồ sơ đang được giữ bởi "+old.Hold.Officer+". Hãy chờ nhả hoặc hết hạn.");
            Activity(c,t,old.Hold,"Hết hạn / không còn hiệu lực",now);RemoveLease(c,t);
        }
        string token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var hold=new ReviewHold(id,revision,officer,DateTimeOffset.FromUnixTimeSeconds(now.Add(ReviewHoldDuration).ToUnixTimeSeconds()));
        using(var cmd=Command(c,t,"INSERT INTO review_hold(id,applicant_id,revision,officer,session_id,token,until_utc) VALUES(1,$i,$r,$o,$s,$t,$u)",
            ("$i",id),("$r",revision),("$o",officer),("$s",LeaseValue(session)),("$t",LeaseValue(token)),("$u",hold.Until.ToUnixTimeSeconds())))cmd.ExecuteNonQuery();
        Activity(c,t,hold,"Nhận xử lý",now);t.Commit();return new(hold,token);
    }
    internal ReviewTicket RenewReview(string officer,string session,string token)
    {
        using var c=Open();using var t=BeginStore(c);var now=reviewClock.GetUtcNow();
        var lease=RequireLease(c,t,officer,session,token,now);
        if(!MatchesHead(ReadWorkspace(c,t).Workspace,lease.Hold.ApplicantId,lease.Hold.Revision))throw new InvalidOperationException("Hồ sơ đã thay đổi.");
        var hold=lease.Hold with {Until=DateTimeOffset.FromUnixTimeSeconds(now.Add(ReviewHoldDuration).ToUnixTimeSeconds())};
        using(var cmd=Command(c,t,"UPDATE review_hold SET until_utc=$u WHERE id=1",("$u",hold.Until.ToUnixTimeSeconds())))cmd.ExecuteNonQuery();
        Activity(c,t,hold,"Gia hạn",now);t.Commit();return new(hold,token);
    }
    internal void ReleaseReview(string officer,string session,string token)
    {
        using var c=Open();using var t=BeginStore(c);var now=reviewClock.GetUtcNow();
        var lease=RequireLease(c,t,officer,session,token,now);
        Activity(c,t,lease.Hold,"Nhả hồ sơ",now);RemoveLease(c,t);t.Commit();
    }
    internal StaffReviewResult CompleteReview(string officer,string session,long version,string token,string id,int revision,ReviewDocuments? evidence,string? note,bool practiceLoaded=false,IReadOnlyList<ReviewBasis>? basis=null)
    {
        using var c=Open();using var t=BeginStore(c);var now=reviewClock.GetUtcNow();
        var lease=RequireLease(c,t,officer,session,token,now);
        var ws=AdmissionWorkspace.Restore(RequireVersion(c,t,version));
        if(lease.Hold.ApplicantId!=id || lease.Hold.Revision!=revision || !MatchesHead(ws,id,revision))
            throw new InvalidOperationException("Phiếu không khớp với hồ sơ đã nhận hoặc không còn ở đầu FIFO.");
        if(practiceLoaded)RequirePracticePack(c,t,ws.Find(id)!);
        var result=ws.ReviewNext(evidence,note);
        if(basis is {Count:>0})SaveBasis(c,t,ws.ReviewHistory(id)[^1],basis);
        if(!ws.CheckInvariant())throw new InvalidOperationException("Kết quả vi phạm bất biến.");
        string snapshot=ws.SnapshotJson();_=AdmissionWorkspace.Restore(snapshot);
        using(var cmd=Command(c,t,"UPDATE workspace SET version=version+1,snapshot=$s WHERE id=1 AND version=$v",("$s",snapshot),("$v",version)))
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Xung đột phiên bản.");
        if(sqlServer)WriteRelational(c,t,ws,false);
        Activity(c,t,lease.Hold,"Ghi kết quả: "+Labels.Status(result.Status),now);
        RemoveLease(c,t);t.Commit();return new(new(checked(version+1),ws),result);
    }
    // A general save may append or update unrelated records, but cannot invalidate a live FIFO hold.
    private void ProtectHeldHead(DbConnection c,DbTransaction t,AdmissionWorkspace next)
    {
        var lease=ReadLease(c,t);
        if(lease is not null && lease.Hold.Until>reviewClock.GetUtcNow() && !MatchesHead(next,lease.Hold.ApplicantId,lease.Hold.Revision))
            throw new InvalidOperationException("Hồ sơ đầu FIFO đang được cán bộ giữ. Nhả hồ sơ hoặc chờ hết hạn trước khi sửa/lưu trữ.");
    }
}
