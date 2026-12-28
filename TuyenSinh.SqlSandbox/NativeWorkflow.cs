using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

internal sealed class WorkflowConflict(string message) : InvalidOperationException(message) { }
internal sealed record WorkflowTicket(string Period, long Sequence, string Code, int Revision, string Token, DateTimeOffset Until);

/// <summary>Native SQL write slice for synthetic legacy applications only. Never wired into Web.
/// All writers must take the same period lock before accessing queue, revision or lease.</summary>
internal sealed partial class NativeWorkflow
{
    private readonly Func<SandboxContext> open;
    private readonly DemoAccounts accounts;
    private readonly TimeProvider clock;
    internal NativeWorkflow(Func<SandboxContext> open,DemoAccounts accounts,TimeProvider clock)
    {this.open=open;this.accounts=accounts;this.clock=clock;}
    internal const string FirstPeriod = "WORKFLOW-DEMO", SecondPeriod = "WORKFLOW-DEMO-2", DetailPeriod = "DETAIL-DEMO";
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(2);
    internal sealed class InjectedFailure : Exception { }
    private static string Digest(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private (string Officer,string Session) Authorize(ClaimsPrincipal user,string period)
    {
        accounts.RequireStaff(user);
        string officer=user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        // Static synthetic grants only. Imported and unknown periods are always denied.
        if(!((period==FirstPeriod || period==DetailPeriod) && officer is ("canbo" or "canbo2") || period==SecondPeriod && officer=="canbo2"))
            throw new UnauthorizedAccessException("Không có quyền trên đợt thử nghiệm.");
        return (officer,Digest(user.FindFirst(AdmissionRoles.SessionClaim)!.Value));
    }
    private static async Task<AdmissionPeriod> LockAsync(SandboxContext db,string period)
    {
        var rows=await db.Periods.FromSqlInterpolated(
            $"SELECT * FROM dbo.AdmissionPeriods WITH (UPDLOCK,HOLDLOCK) WHERE Code={period}").ToListAsync();
        return rows.Single();
    }
    private static void Log(SandboxContext db,string period,long seq,string who,string action,DateTimeOffset now)=>
        db.WorkflowEvents.Add(new(){PeriodCode=period,Sequence=seq,Officer=who,Action=action,OccurredAt=now});

    private static Applicant Validate(Applicant raw)
    {
        var ws=new AdmissionWorkspace();ws.Add(raw);
        var a=ws.Find(raw.Id)!;
        if(!a.Id.StartsWith("DEMO-",StringComparison.Ordinal) || a.Evidence is not null || raw.Registration is not null)
            throw new ArgumentException("Chỉ hồ sơ giả lập DEMO- dạng đơn giản.");
        foreach(var score in new[]{a.Score1,a.Score2,a.Score3})
            if(decimal.Round(score,8)!=score)throw new ArgumentException("Tối đa tám chữ số thập phân.");
        return a;
    }

    internal async Task<byte[]> SubmitAsync(ClaimsPrincipal user,string period,Applicant raw,byte[]? expected=null)
    {
        Authorize(user,period);
        if(period==DetailPeriod)throw new WorkflowConflict("Dùng luồng phiếu chi tiết.");
        var a=Validate(raw);
        await using var db=open();
        await using var tx=await db.Database.BeginTransactionAsync();
        var p=await LockAsync(db,period);
        var (officer,_)=Authorize(user,period);
        var row=await db.Applications.SingleOrDefaultAsync(x=>x.PeriodCode==period && x.Code==a.Id);
        int revision;
        if(row is null)
        {
            if(expected is not null)throw new WorkflowConflict("Không tìm thấy phiên bản cần sửa.");
            row=new(){PeriodCode=period,Code=a.Id,State=FileStatus.Pending.ToString()};
            db.Applications.Add(row);
            await db.SaveChangesAsync();
            revision=1;
        }
        else
        {
            if(expected is null || !row.RowVersion.SequenceEqual(expected) || row.State!=FileStatus.NeedsCorrection.ToString())
                throw new WorkflowConflict("Chỉ nộp lại hồ sơ cần bổ sung đúng rowversion.");
            revision=checked(row.CurrentRevision!.Value+1);
        }
        db.Versions.Add(new(){PeriodCode=period,Code=a.Id,Revision=revision,Name=a.Name,SampleGroup=a.Group,
            Score1=a.Score1,Score2=a.Score2,Score3=a.Score3,HasDocuments=a.HasDocuments,HasRankingScores=true,HasDetailedForm=false});
        await db.SaveChangesAsync();
        row.CurrentRevision=revision; row.State=FileStatus.Pending.ToString();
        long seq=p.NextSequence;p.NextSequence=checked(seq+1);
        db.Queue.Add(new(){PeriodCode=period,Sequence=seq,Code=a.Id,Revision=revision,Active=true});
        Log(db,period,seq,officer,revision==1?"SUBMIT":"RESUBMIT",clock.GetUtcNow());
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return row.RowVersion.ToArray();
    }

    private static async Task<QueueItem> HeadAsync(SandboxContext db,string period)=>
        await db.Queue.Where(x=>x.PeriodCode==period && x.Active).OrderBy(x=>x.Sequence).FirstOrDefaultAsync()
        ?? throw new WorkflowConflict("FIFO rỗng.");
    private static async Task<Application> CurrentAsync(SandboxContext db,QueueItem q)
    {
        var app=await db.Applications.SingleAsync(x=>x.PeriodCode==q.PeriodCode && x.Code==q.Code);
        if(app.CurrentRevision!=q.Revision || app.State!=FileStatus.Pending.ToString())
            throw new WorkflowConflict("FIFO không khớp phiên bản/trạng thái.");
        return app;
    }

    internal async Task<WorkflowTicket> ClaimAsync(ClaimsPrincipal user,string period)
    {
        Authorize(user,period);
        await using var db=open();
        await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,period);
        var (officer,session)=Authorize(user,period);
        var now=clock.GetUtcNow();
        var head=await HeadAsync(db,period);var app=await CurrentAsync(db,head);
        var lease=await db.Leases.SingleOrDefaultAsync(x=>x.PeriodCode==period);
        if(lease is not null && lease.Until>now)throw new WorkflowConflict("Đầu FIFO đang được giữ.");
        if(lease is null){lease=new(){PeriodCode=period};db.Leases.Add(lease);}
        else Log(db,period,lease.Sequence,lease.Officer,"EXPIRE",now);
        string token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        lease.Sequence=head.Sequence;lease.Officer=officer;lease.SessionHash=session;lease.TokenHash=Digest(token);
        lease.ExpectedVersion=app.RowVersion.ToArray();lease.Until=now+Duration;
        Log(db,period,head.Sequence,officer,"CLAIM",now);
        await db.SaveChangesAsync();await tx.CommitAsync();
        return new(period,head.Sequence,head.Code,head.Revision,token,lease.Until);
    }

    private static async Task<(WorkflowLease Lease,QueueItem Head,Application App)> HeldAsync(
        SandboxContext db,WorkflowTicket ticket,string officer,string session,DateTimeOffset now)
    {
        var lease=await db.Leases.SingleOrDefaultAsync(x=>x.PeriodCode==ticket.Period);
        if(lease is null || lease.Until<=now || lease.Officer!=officer || lease.SessionHash!=session ||
            ticket.Token.Length!=64 || lease.TokenHash!=Digest(ticket.Token) || lease.Sequence!=ticket.Sequence)
            throw new WorkflowConflict("Quyền giữ không hợp lệ hoặc đã hết hạn.");
        var head=await HeadAsync(db,ticket.Period);var app=await CurrentAsync(db,head);
        if(head.Sequence!=lease.Sequence || head.Code!=ticket.Code || head.Revision!=ticket.Revision ||
            !app.RowVersion.SequenceEqual(lease.ExpectedVersion))
            throw new WorkflowConflict("Đầu FIFO hoặc rowversion đã thay đổi.");
        return (lease,head,app);
    }

    internal async Task<WorkflowTicket> RenewAsync(ClaimsPrincipal user,WorkflowTicket ticket)
    {
        Authorize(user,ticket.Period);
        await using var db=open();
        await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,ticket.Period);
        var (officer,session)=Authorize(user,ticket.Period);var now=clock.GetUtcNow();
        var (lease,head,_)=await HeldAsync(db,ticket,officer,session,now);
        lease.Until=now+Duration;
        Log(db,ticket.Period,head.Sequence,officer,"RENEW",now);
        await db.SaveChangesAsync();await tx.CommitAsync();
        return ticket with {Until=lease.Until};
    }
    internal async Task ReleaseAsync(ClaimsPrincipal user,WorkflowTicket ticket)
    {
        Authorize(user,ticket.Period);
        await using var db=open();
        await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,ticket.Period);
        var (officer,session)=Authorize(user,ticket.Period);var now=clock.GetUtcNow();
        var (lease,head,_)=await HeldAsync(db,ticket,officer,session,now);
        db.Leases.Remove(lease);
        Log(db,ticket.Period,head.Sequence,officer,"RELEASE",now);
        await db.SaveChangesAsync();await tx.CommitAsync();
    }

    internal async Task<FileStatus> CompleteAsync(ClaimsPrincipal user,WorkflowTicket ticket,string note="",bool injectFailure=false,ReviewDocuments? evidence=null)
    {
        Authorize(user,ticket.Period);
        await using var db=open();
        await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,ticket.Period);
        var (officer,session)=Authorize(user,ticket.Period);var now=clock.GetUtcNow();
        var (lease,head,app)=await HeldAsync(db,ticket,officer,session,now);
        var rev=await db.Versions.SingleAsync(x=>x.PeriodCode==ticket.Period && x.Code==head.Code && x.Revision==head.Revision);
        var ws=new AdmissionWorkspace();
        string? evidenceJson=null;
        if(rev.HasDetailedForm)
        {
            if(evidence is null)throw new WorkflowConflict("Cần nhập dữ liệu đối chiếu.");
            var form=await db.NativeForms.SingleAsync(x=>x.PeriodCode==ticket.Period && x.Code==head.Code && x.Revision==head.Revision);
            var declared=JsonSerializer.Deserialize<Applicant>(form.Payload) ?? throw new InvalidDataException("Phiếu rỗng.");
            if(declared.Id!=head.Code || declared.Revision!=head.Revision || declared.Registration?.Form2026 is null)
                throw new InvalidDataException("Phiếu không khớp revision.");
            // Restore the immutable declaration; do not issue a new OTP while reviewing.
            ws=AdmissionWorkspace.Restore(JsonSerializer.Serialize(new WorkspaceSnapshot(1,[declared],[declared.Id],[],[])));
            evidenceJson=JsonSerializer.Serialize(evidence);
            if(evidenceJson.Length>200_000)throw new ArgumentException("Dữ liệu đối chiếu quá lớn.");
            evidence=JsonSerializer.Deserialize<ReviewDocuments>(evidenceJson)!;
            // Missing source BLOB cannot support a claimed transcript.
            var kinds=await db.NativeDocuments.Where(x=>x.PeriodCode==ticket.Period && x.Code==head.Code && x.Revision==head.Revision).Select(x=>x.Kind).ToListAsync();
            if(evidence.Transcript is not null && !SqliteWorkspaceStore.Kinds.Take(4).All(kinds.Contains))
                throw new WorkflowConflict("Chưa đính kèm đủ học bạ phiên bản hiện tại.");
            var ext=evidence.Extended;ext?.ValidateShape();
            if(ext is not null && (ext.HasFamilyCertificate&&!kinds.Contains("Chứng nhận gia đình liệt sĩ") ||
               ext.HasMeritCertificate&&!kinds.Contains("Bằng Tổ quốc ghi công") ||
               ext.Relatives.Count>0&&!kinds.Contains("Danh sách thân nhân") ||
               ext.HasIelts&&!kinds.Contains("IELTS") || ext.HasOtherCertificate&&!kinds.Contains("Chứng từ khác")))
                throw new WorkflowConflict("Thông tin đối chiếu chưa có minh chứng đính kèm.");
        }
        else
        {
            if(evidence is not null)throw new WorkflowConflict("Hồ sơ đơn giản không có phiếu chi tiết.");
            ws.Add(new(rev.Code,rev.Name,rev.SampleGroup,rev.Score1,rev.Score2,rev.Score3,rev.HasDocuments));
        }
        var reviewed=ws.ReviewNext(evidence,note);
        var round=ws.ReviewHistory().Single();
        app.State=reviewed.Status.ToString();head.Active=false;db.Leases.Remove(lease);
        db.WorkflowResults.Add(new(){PeriodCode=ticket.Period,Sequence=head.Sequence,Officer=officer,
            Outcome=app.State,Note=round.Note,ItemsJson=JsonSerializer.Serialize(round.Items),EvidenceJson=evidenceJson,OccurredAt=now});
        Log(db,ticket.Period,head.Sequence,officer,"COMPLETE",now);
        await db.SaveChangesAsync();
        if(injectFailure)throw new InjectedFailure();
        await tx.CommitAsync();
        return reviewed.Status;
    }
}
