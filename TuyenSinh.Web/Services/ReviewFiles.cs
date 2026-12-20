using System.Globalization;
using System.Security.Claims;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Created from a server-rendered check or review. No file path, receipt or URL is supplied by the browser.</summary>
public sealed record ReviewFileRequest(string ApplicantId,int Revision,long Version,DateTimeOffset? ReviewedAt,CheckItem Item)
{
    public long? RoundId {get;init;}
    public static ReviewFileRequest Saved(ReviewRound round,long version,CheckItem item)
    {
        if(!round.Items.Contains(item))throw new ArgumentException("Mục này không thuộc lần đối chiếu đã chọn.");
        return new(round.ApplicantId,round.Revision,version,round.Time,item){RoundId=round.Sequence};
    }
}

public sealed class ReviewFiles(SqliteWorkspaceStore store,DemoAccounts accounts)
{
    private void Authorize(ClaimsPrincipal actor,ReviewFileRequest request)
    {
        accounts.RequireIntake(actor,store.IntakeId);
        accounts.RequireDocument(actor,request.ApplicantId,staffOnly:request.ReviewedAt is null);
        if(actor.IsInRole(AdmissionRoles.Candidate) && !store.HasCandidateAccess(accounts.RequireCandidate(actor)))
            throw new UnauthorizedAccessException("Phiên tra cứu đã hết hiệu lực.");
    }

    public static bool IsRelated(ReviewFileRequest request,StoredDocument file)
    {
        if(request.Revision<=0 || file.ApplicantId!=request.ApplicantId || file.Revision!=request.Revision ||
            !CorrectionGuide.Documents(request.Item).Contains(file.Kind))return false;
        // A supplement can produce another review without increasing the form revision.
        return request.ReviewedAt is null ||
            (DateTimeOffset.TryParse(file.UploadedUtc,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var uploaded)
             && uploaded<=request.ReviewedAt.Value);
    }

    public List<StoredDocument> List(ClaimsPrincipal actor,ReviewFileRequest request)
    {
        Authorize(actor,request);
        var kinds=CorrectionGuide.Documents(request.Item);
        return store.Documents(request.Version,request.ApplicantId)
            .Where(x=>IsRelated(request,x))
            .OrderBy(x=>Array.IndexOf(kinds,x.Kind)).ThenByDescending(x=>x.Id).ToList();
    }

    public ReviewBasis? SavedBasis(ClaimsPrincipal actor,ReviewFileRequest request)
    {
        Authorize(actor,request);
        return store.FindBasis(request);
    }

    public async Task<ReviewBasis> ChooseAsync(ClaimsPrincipal actor,ReviewFileRequest request,long fileId,int page,LocalOcrService local)
    {
        accounts.RequireStaff(actor);
        if(request.ReviewedAt is not null || request.Item.FieldId is not string key || page is <1 or >30)
            throw new InvalidOperationException("Chỉ chọn trang 1–30 trong bản xem trước.");
        var file=Read(actor,request,fileId);
        if(file.Info.Mime=="application/pdf")await local.CheckPdfPageAsync(file,page);
        else if(page!=1)throw new InvalidOperationException("Ảnh chỉ có một trang.");
        accounts.RequireStaff(actor);
        return new(key,file.Info,page);
    }

    public DocumentContent Read(ClaimsPrincipal actor,ReviewFileRequest request,long documentId)
    {
        Authorize(actor,request);
        var file=store.GetDocument(request.Version,request.ApplicantId,documentId);
        if(!IsRelated(request,file.Info))throw new InvalidOperationException("Tệp không thuộc mục hoặc lần thẩm định này.");
        return file;
    }
}
