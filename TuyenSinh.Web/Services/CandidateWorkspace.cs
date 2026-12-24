using System.Security.Claims;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;
public sealed record CandidateView(long Version, Applicant? Applicant, int? QueuePosition, List<ReviewRound> Rounds, List<AuditEntry> Timeline)
{
    public SubmissionReceipt? Receipt {get;init;}
    public bool AwaitingLead {get;init;}
}

/// <summary>Candidate-facing service: never returns the shared workspace or accepts an applicant ID
/// from the browser. Operations bind to a receipt-scoped session and validate the version.</summary>
public sealed class CandidateWorkspace(SqliteWorkspaceStore store, DemoAccounts accounts)
{
    private CandidateIdentity RequireCurrentAccess(ClaimsPrincipal user)
    {
        accounts.RequireIntake(user,store.IntakeId);
        var own=accounts.RequireCandidate(user);
        if(!store.HasCandidateAccess(own))throw new UnauthorizedAccessException("Mã tra cứu không còn hiệu lực.");
        return own;
    }
    public CandidateView Load(ClaimsPrincipal user)
    {
        accounts.RequireIntake(user,store.IntakeId);
        var own=accounts.RequireCandidate(user);
        var snapshot=store.CandidateSnapshot(own);
        return Project(snapshot.Saved,own.ApplicantId) with {Receipt=snapshot.Receipt,AwaitingLead=snapshot.AwaitingLead};
    }
    public string? ApprovedIdentity(ClaimsPrincipal user)=>store.ApprovedIdentity(RequireCurrentAccess(user));
    public StoredCandidateDraft? LoadDraft(ClaimsPrincipal user)=>store.LoadDraft(RequireCurrentAccess(user));
    public StoredCandidateDraft SaveDraft(ClaimsPrincipal user,int baseRevision,CandidateDraft draft,string? expectedTag)
        =>store.SaveDraft(RequireCurrentAccess(user),baseRevision,draft,expectedTag);
    public int AttachPracticePictures(ClaimsPrincipal user,long version,int revision)
        => store.AddPracticePictures(RequireCurrentAccess(user),version,revision);
    public void DeleteDraft(ClaimsPrincipal user,string? expectedTag)=>store.DeleteDraft(RequireCurrentAccess(user),expectedTag);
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
    public CandidateView Submit(ClaimsPrincipal user,long expected,Applicant proposed,DemoPhoneVerification otp,string? draftTag=null,Guid? requestId=null,bool firstSubmission=false)
    {
        var own=RequireCurrentAccess(user);
        if(proposed.Id!=own.ApplicantId || proposed.Registration is not RegistrationDetails detail || detail.Phone!=own.Phone || detail.Form2026 is null)
            throw new UnauthorizedAccessException("Phiếu phải thuộc đúng phiên hồ sơ và số điện thoại mẫu đã chọn.");
        var request=SubmissionRequest.Create(requestId,"Nộp phiếu",proposed);
        if(firstSubmission)
        {
            var receipt=store.SubmitFirst(own,request,proposed,otp,draftTag,()=>{
                if(accounts.RequireCandidate(user)!=own)throw new UnauthorizedAccessException();
            });
            return Load(user) with {Receipt=receipt};
        }
        return SubmitOnce(user,own,request,expected,draftTag,ws=>{
            var existing=ws.Find(own.ApplicantId);
            if(existing is not null && existing.Status!=FileStatus.NeedsCorrection)
                throw new InvalidOperationException("Chỉ sửa phiếu khi cán bộ yêu cầu bổ sung.");
            ws.SubmitRegistration(proposed,otp,existing is not null);
        });
    }

    private CandidateView SubmitOnce(ClaimsPrincipal user,CandidateIdentity own,SubmissionRequest request,
        long expected,string? draftTag,Action<AdmissionWorkspace> apply)
    {
        // A retried request is read-only, even after OTP consumption or a change of queue position.
        if(store.Receipt(own,request) is { } prior)return Load(user) with {Receipt=prior};
        try
        {
            var saved=AtVersion(expected);
            apply(saved.Workspace);
            RequireCurrentAccess(user);
            long version=store.SaveCandidate(saved.Workspace,expected,own,draftTag,request);
            return Project(new(version,saved.Workspace),own.ApplicantId) with {Receipt=store.Receipt(own,request)};
        }
        catch(InvalidOperationException)
        {
            if(store.Receipt(own,request) is { } concurrent)return Load(user) with {Receipt=concurrent};
            throw;
        }
    }
    public CandidateView Supplement(ClaimsPrincipal user,long expected,string note,Guid? requestId=null)
    {
        var own=RequireCurrentAccess(user);
        var request=SubmissionRequest.Create(requestId,"Bổ sung chứng từ",note.Trim());
        return SubmitOnce(user,own,request,expected,null,ws=>ws.ResubmitEvidence(own.ApplicantId,note));
    }
}
