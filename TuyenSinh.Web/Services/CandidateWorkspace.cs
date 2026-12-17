using System.Security.Claims;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;
public sealed record CandidateView(long Version, Applicant? Applicant, int? QueuePosition, List<ReviewRound> Rounds, List<AuditEntry> Timeline);

/// <summary>Candidate-facing service: never returns the shared workspace or accepts an applicant ID
/// from the browser. All operations bind to the authenticated account and validate the version.</summary>
public sealed class CandidateWorkspace(SqliteWorkspaceStore store, DemoAccounts accounts)
{
    public CandidateView Load(ClaimsPrincipal user)
    {
        var own=accounts.RequireCandidate(user);var saved=store.LoadOrCreate();
        return Project(saved,own.ApplicantId);
    }
    private static CandidateView Project(StoredWorkspace saved,string id)
    {
        var ws=saved.Workspace;var applicant=ws.Find(id);int? position=null;
        var pending=ws.Pending();for(int i=0;i<pending.Length;i++)if(pending[i]==id){position=i+1;break;}
        return new(saved.Version,applicant,position,ws.ReviewHistory(id),ws.ApplicantTimeline(id));
    }
    private StoredWorkspace AtVersion(long expected)
    {
        var saved=store.LoadOrCreate();if(saved.Version!=expected)throw new InvalidOperationException("Kho đã thay đổi. Nạp lại tiến độ trước khi nộp hoặc bổ sung.");return saved;
    }
    public CandidateView Submit(ClaimsPrincipal user,long expected,Applicant proposed,DemoPhoneVerification otp)
    {
        var own=accounts.RequireCandidate(user);
        if(proposed.Id!=own.ApplicantId || proposed.Registration is not RegistrationDetails detail || detail.Phone!=own.Phone || detail.Form2026 is null)
            throw new UnauthorizedAccessException("Phiếu phải thuộc đúng tài khoản và số điện thoại mẫu đã gán.");
        var saved=AtVersion(expected);var existing=saved.Workspace.Find(own.ApplicantId);
        if(existing is not null && existing.Status!=FileStatus.NeedsCorrection)
            throw new InvalidOperationException("Chỉ sửa phiếu khi cán bộ yêu cầu bổ sung.");
        saved.Workspace.SubmitRegistration(proposed,otp,existing is not null);
        accounts.RequireCandidate(user);
        long version=store.Save(saved.Workspace,expected);
        return Project(new(version,saved.Workspace),own.ApplicantId);
    }
    public CandidateView Supplement(ClaimsPrincipal user,long expected,string note)
    {
        var own=accounts.RequireCandidate(user);var saved=AtVersion(expected);
        saved.Workspace.ResubmitEvidence(own.ApplicantId,note);
        accounts.RequireCandidate(user);
        long version=store.Save(saved.Workspace,expected);
        return Project(new(version,saved.Workspace),own.ApplicantId);
    }
}
