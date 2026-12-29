using System.Security.Claims;
using System.Threading.Channels;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

internal sealed record IntakeNotice(long Sequence,DateTimeOffset At,string Text,int Revision);
internal sealed record NoticePage(List<IntakeNotice> Items,long ReadThrough)
{
    public int Unread=>Items.Count(x=>x.Sequence>ReadThrough);
}

// The channel carries a wake-up only. Coalescing bursts is safe because each listener
// rereads committed history under its own credentials instead of appending payloads.
internal sealed class NoticeHub
{
    internal sealed class Listener(NoticeHub owner,int intake,string? candidate,Guid session):IDisposable
    {
        private readonly Channel<byte> pending=Channel.CreateBounded<byte>(1);
        internal ChannelReader<byte> Changes=>pending.Reader;
        internal void Wake(int scope,string? recipient,bool reset,Guid? onlySession)
        {
            if(scope==intake && (reset || recipient==candidate) && (onlySession is null || session==onlySession))
                pending.Writer.TryWrite(1);
        }
        public void Dispose()
        {
            lock(owner.gate)owner.listeners.Remove(this);
            pending.Writer.TryComplete();
        }
    }
    private readonly object gate=new();
    private readonly List<Listener> listeners=[];
    internal Listener Listen(int intake,string? candidate,Guid session)
    {
        var listener=new Listener(this,intake,candidate,session);
        lock(gate)listeners.Add(listener);
        return listener;
    }
    internal void Changed(int intake,string? candidate=null,bool reset=false,Guid? onlySession=null)
    {
        lock(gate)
            foreach(var listener in listeners)listener.Wake(intake,candidate,reset,onlySession);
    }
}

public sealed partial class DemoAccounts
{
    internal (Guid Session,CandidateIdentity? Own,string Name,long ReadThrough) NoticeScope(
        ClaimsPrincipal actor,int intake,long? mark=null)
    {
        var session=ActiveSession(actor);
        if(session is null || session.Intake!=intake ||
           (session.Role==AdmissionRoles.Candidate && session.Candidate is null))
            throw new UnauthorizedAccessException("Phiên không còn quyền xem thông báo.");
        lock(gate)
        {
            if(mark is long through && through>session.NoticesRead)session.NoticesRead=through;
            return (session.Reference,session.Candidate,session.Name,session.NoticesRead);
        }
    }
}

public sealed partial class SqliteWorkspaceStore
{
    private readonly NoticeHub notices=new();

    internal NoticeHub.Listener SubscribeNotices(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        var scope=accounts.NoticeScope(actor,IntakeId);
        if(scope.Own is { } own && !HasCandidateAccess(own))throw new UnauthorizedAccessException();
        return notices.Listen(IntakeId,scope.Own?.ApplicantId,scope.Session);
    }

    // Only fixed, candidate-facing phrases. Do not surface staff identifiers, notes,
    // internal review actions, receipt secrets or tentative outcomes.
    private static readonly Dictionary<string,string> PublicUpdates=new(StringComparer.Ordinal)
    {
        [QueuePulse.ResultPrefix+Labels.Status(FileStatus.NeedsCorrection)]="Cần bổ sung hồ sơ. Xem các mục cần sửa trong phần tiến độ.",
        [QueuePulse.ResultPrefix+Labels.Status(FileStatus.Verified)]="Đã kiểm tra hồ sơ. Đây chưa phải kết quả xét tuyển.",
        ["Chuyển trưởng ban duyệt"]="Hồ sơ đang chờ trưởng ban duyệt.",
        ["Trả thẩm định lại"]="Hồ sơ được chuyển lại để kiểm tra thêm.",
        ["Nhận yêu cầu xem lại"]="Cán bộ đã tiếp nhận yêu cầu xem lại.",
        ["Xem lại và giữ kết quả"]="Đã xem lại và giữ nguyên kết quả thẩm định.",
        ["Chuyển phúc tra"]="Hồ sơ đã được đưa vào hàng chờ phúc tra."
    };

    internal NoticePage ReadNotices(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        var scope=accounts.NoticeScope(actor,IntakeId);
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var rows=new List<IntakeNotice>();
        string select=sqlServer?"SELECT TOP (10) ":"SELECT ";
        string limit=sqlServer?"":" LIMIT 10";
        if(scope.Own is { } own)
        {
            RequireGrant(c,t,own);
            var keys=PublicUpdates.Keys.Select((action,i)=>("$act"+i,(object)action)).ToArray();
            string names=string.Join(",",keys.Select(x=>x.Item1));
            using var cmd=Command(c,t,select+"id,utc,revision,action FROM review_activity WHERE applicant_id=$own "+
                $"AND action IN ({names}) ORDER BY id DESC"+limit,[("$own",own.ApplicantId),..keys]);
            using var r=cmd.ExecuteReader();
            while(r.Read())
                if(PublicUpdates.TryGetValue(r.GetString(3),out var text))
                    rows.Add(new(r.GetInt64(0),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(1)),text,r.GetInt32(2)));
        }
        else
        {
            RequireGrantForOfficer(c,t,scope.Name);
            using var cmd=Command(c,t,select+"seq,utc,revision,operation,applicant_id FROM submission_receipts ORDER BY seq DESC"+limit);
            using var r=cmd.ExecuteReader();
            while(r.Read())
            {
                int revision=r.GetInt32(2);
                string title=r.GetString(3)=="Bổ sung chứng từ"?"Bổ sung chứng từ":revision>1?"Nộp lại phiếu":"Phiếu mới";
                rows.Add(new(r.GetInt64(0),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(1)),title+" · "+r.GetString(4),revision));
            }
        }
        t.Commit();
        return new(rows,accounts.NoticeScope(actor,IntakeId).ReadThrough);
    }

    internal void MarkNoticesRead(ClaimsPrincipal actor,DemoAccounts accounts,NoticePage displayed)
    {
        if(displayed.Items.Count==0)return;
        // A newer event may have arrived after the user opened the list.
        var scope=accounts.NoticeScope(actor,IntakeId,displayed.Items[0].Sequence);
        notices.Changed(IntakeId,scope.Own?.ApplicantId,onlySession:scope.Session);
    }
}
