using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

internal sealed record DraftView(Applicant Proposal,int BaseRevision,int Step,DateTimeOffset Expires,byte[] Version);
internal sealed partial class NativeWorkflow
{
    // Only trusted test harness issues these candidate sessions. No public receipt/login endpoint.
    private CandidateIdentity Candidate(ClaimsPrincipal user)
    {
        var own=accounts.RequireCandidate(user);
        if(!(own.ApplicantId=="DEMO-DETAIL-A" && own.Phone=="0900000001" ||
             own.ApplicantId=="DEMO-DETAIL-B" && own.Phone=="0900000002"))
            throw new UnauthorizedAccessException("Phiên thí sinh không thuộc fixture chi tiết.");
        return own;
    }
    private static void Bound(CandidateIdentity own,Applicant raw)
    {
        if(raw.Id!=own.ApplicantId || raw.Registration?.Phone!=own.Phone ||
           raw.Registration.Form2026?.Identity!="CC-MAU-"+own.ApplicantId)
            throw new UnauthorizedAccessException("Phiếu không thuộc định danh mô phỏng đã cấp.");
        if(raw.Evidence is not null || raw.Check is not null)throw new ArgumentException("Thí sinh không được tự thẩm định.");
    }
    private static string Payload(Applicant raw)
    {
        var json=JsonSerializer.Serialize(raw);
        if(json.Length>200_000)throw new ArgumentException("Phiếu quá lớn.");
        return json;
    }
    private static Task<Application?> OwnApp(SandboxContext db,string code)=>
        db.Applications.SingleOrDefaultAsync(x=>x.PeriodCode==DetailPeriod && x.Code==code);
    private static Task<NativeDraft?> OwnDraft(SandboxContext db,string code)=>
        db.NativeDrafts.SingleOrDefaultAsync(x=>x.PeriodCode==DetailPeriod && x.Code==code);
    private static void CheckDraftTag(NativeDraft? draft,byte[]? tag,DateTimeOffset now)
    {
        if(draft is not null && draft.Expires<=now)draft=null;
        if(draft is null ? tag is not null : tag is null || !draft.RowVersion.SequenceEqual(tag))
            throw new WorkflowConflict("Bản nháp đã thay đổi hoặc hết hạn.");
    }
    private static void Editable(Application? app,int baseRevision)
    {
        if((app?.CurrentRevision??0)!=baseRevision || app is not null && app.State!="NeedsCorrection")
            throw new WorkflowConflict("Không thể sửa phiếu ở trạng thái/phiên bản hiện tại.");
    }
    internal async Task<DraftView> SaveDraftAsync(ClaimsPrincipal user,Applicant raw,int baseRevision,int step,byte[]? tag)
    {
        var own=Candidate(user);Bound(own,raw);
        if(step is <1 or >5)throw new ArgumentOutOfRangeException(nameof(step));
        var payload=Payload(raw);
        await using var db=open();await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,DetailPeriod);Candidate(user);
        var app=await OwnApp(db,own.ApplicantId);Editable(app,baseRevision);
        var draft=await OwnDraft(db,own.ApplicantId);var now=clock.GetUtcNow();CheckDraftTag(draft,tag,now);
        if(draft is null){draft=new(){PeriodCode=DetailPeriod,Code=own.ApplicantId};db.NativeDrafts.Add(draft);}
        draft.BaseRevision=baseRevision;draft.Step=step;draft.Payload=payload;draft.Expires=now.AddHours(24);
        await db.SaveChangesAsync();await tx.CommitAsync();
        return new(JsonSerializer.Deserialize<Applicant>(payload)!,baseRevision,step,draft.Expires,draft.RowVersion.ToArray());
    }
    internal async Task<DraftView?> LoadDraftAsync(ClaimsPrincipal user)
    {
        var own=Candidate(user);
        await using var db=open();await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,DetailPeriod);Candidate(user);
        var draft=await OwnDraft(db,own.ApplicantId);
        if(draft is null || draft.Expires<=clock.GetUtcNow()){await tx.CommitAsync();return null;}
        var app=await OwnApp(db,own.ApplicantId);Editable(app,draft.BaseRevision);
        var raw=JsonSerializer.Deserialize<Applicant>(draft.Payload)!;Bound(own,raw);
        await tx.CommitAsync();return new(raw,draft.BaseRevision,draft.Step,draft.Expires,draft.RowVersion.ToArray());
    }
    internal async Task<byte[]> SubmitDetailedAsync(ClaimsPrincipal user,Applicant raw,DemoPhoneVerification otp,byte[]? expected=null,byte[]? draftTag=null,bool injectFailure=false)
    {
        var own=Candidate(user);Bound(own,raw);
        // Deep-copy before awaiting SQL; a mutable form or array owned by caller must not change mid-transaction.
        raw=JsonSerializer.Deserialize<Applicant>(Payload(raw))!;Bound(own,raw);
        await using var db=open();await using var tx=await db.Database.BeginTransactionAsync();
        var p=await LockAsync(db,DetailPeriod);Candidate(user);
        var app=await OwnApp(db,own.ApplicantId);
        if(app is null ? expected is not null : expected is null || !app.RowVersion.SequenceEqual(expected) || app.State!="NeedsCorrection")
            throw new WorkflowConflict("Phiên bản phiếu đã thay đổi hoặc không được nộp lại.");
        var draft=await OwnDraft(db,own.ApplicantId);CheckDraftTag(draft,draftTag,clock.GetUtcNow());
        if(draft is not null && draft.Expires>clock.GetUtcNow() && draft.BaseRevision!=(app?.CurrentRevision??0))
            throw new WorkflowConflict("Bản nháp thuộc phiên bản cũ.");
        var ws=new AdmissionWorkspace();
        // Single-use demo OTP bound to applicant and phone, validated by Core.
        // A rollback after consuming OTP requires issuing a fresh OTP, never restores the secret.
        ws.SubmitRegistration(raw,otp);
        var a=ws.Find(own.ApplicantId)!;int revision=checked((app?.CurrentRevision??0)+1);
        a=a with {Revision=revision};
        var f=a.Registration!.Form2026!;
        if(app is null){app=new(){PeriodCode=DetailPeriod,Code=a.Id,State="Pending"};db.Applications.Add(app);await db.SaveChangesAsync();}
        db.Versions.Add(new(){PeriodCode=DetailPeriod,Code=a.Id,Revision=revision,Name=a.Name,SampleGroup=a.Group,
            Score1=a.Score1,Score2=a.Score2,Score3=a.Score3,HasRankingScores=a.HasRankingScores,HasDocuments=false,HasDetailedForm=true});
        db.NativeForms.Add(new(){PeriodCode=DetailPeriod,Code=a.Id,Revision=revision,Payload=Payload(a)});
        for(int i=0;i<f.Years.Length;i++)
        {
            var year=f.Years[i];int grade=i+10;
            db.Years.Add(new(){PeriodCode=DetailPeriod,Code=a.Id,Revision=revision,Grade=grade,DeclaredSchool=year.School,
                SchoolCode=year.SchoolCode,Region=year.Region,ProvinceCode=year.ProvinceCode,ReportingPeriod=year.Period,
                Academic=year.Academic,Conduct=year.Conduct,Term1Academic=year.Term1Academic,Term1Conduct=year.Term1Conduct});
            foreach(var (term,marks) in new (string,decimal?[])[]{("FULL_YEAR",year.Marks),("HK1",year.Term1Marks),("HK2",year.Term2Marks),("REASSESSMENT",year.ReassessmentMarks)})
                for(int j=0;j<marks.Length;j++)
                {
                    if(marks[j] is decimal score && decimal.Round(score,8)!=score)throw new ArgumentException("Điểm tối đa 8 chữ số thập phân.");
                    db.Scores.Add(new(){PeriodCode=DetailPeriod,Code=a.Id,Revision=revision,Grade=grade,SubjectId=j+1,Term=term,Score=marks[j]});
                }
        }
        await db.SaveChangesAsync();
        app.CurrentRevision=revision;app.State="Pending";
        long seq=p.NextSequence;p.NextSequence=checked(seq+1);
        db.Queue.Add(new(){PeriodCode=DetailPeriod,Sequence=seq,Code=a.Id,Revision=revision,Active=true});
        Log(db,DetailPeriod,seq,a.Id,revision==1?"SUBMIT":"RESUBMIT",clock.GetUtcNow());
        if(draft is not null)db.NativeDrafts.Remove(draft);
        await db.SaveChangesAsync();
        if(injectFailure)throw new InjectedFailure();
        await tx.CommitAsync();return app.RowVersion.ToArray();
    }
    internal async Task<Guid> UploadAsync(ClaimsPrincipal user,int revision,string kind,string name,byte[] bytes)
    {
        var own=Candidate(user);
        if(!SqliteWorkspaceStore.Kinds.Contains(kind) || name.Length is <1 or >180 || name!=Path.GetFileName(name) ||
            name.Contains('\\') || name.Any(char.IsControl) || string.IsNullOrWhiteSpace(name) || bytes.Length is <1 or >10485760)throw new ArgumentException("Chứng từ mẫu không hợp lệ.");
        bytes=bytes.ToArray();var mime=SqliteWorkspaceStore.MimeFor(name,bytes);
        await using var db=open();await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,DetailPeriod);Candidate(user);
        var app=await OwnApp(db,own.ApplicantId);
        if(app is null || app.State!="Pending" || app.CurrentRevision!=revision)throw new WorkflowConflict("Chỉ tải tài liệu cho phiếu đang chờ đúng phiên bản.");
        var q=await db.Queue.SingleAsync(x=>x.PeriodCode==DetailPeriod && x.Code==own.ApplicantId && x.Active);
        var now=clock.GetUtcNow();
        if(await db.Leases.AnyAsync(x=>x.PeriodCode==DetailPeriod && x.Sequence==q.Sequence && x.Until>now))
            throw new WorkflowConflict("Cán bộ đang đối chiếu hồ sơ.");
        var doc=new NativeDocument{PeriodCode=DetailPeriod,Code=own.ApplicantId,Revision=revision,Id=Guid.NewGuid(),
            Kind=kind,Name=name,Mime=mime,UploadedAt=now,Content=bytes,Sha256=Convert.ToHexString(SHA256.HashData(bytes))};
        db.NativeDocuments.Add(doc);await db.SaveChangesAsync();await tx.CommitAsync();return doc.Id;
    }
    internal async Task<NativeDocument?> ReadOwnDocumentAsync(ClaimsPrincipal user,int revision,Guid id)
    {
        var own=Candidate(user);await using var db=open();
        var row=await db.NativeDocuments.AsNoTracking().SingleOrDefaultAsync(x=>x.PeriodCode==DetailPeriod && x.Code==own.ApplicantId && x.Revision==revision && x.Id==id);
        Candidate(user);return row;
    }
    internal async Task<NativeDocument?> ReadHeldDocumentAsync(ClaimsPrincipal user,WorkflowTicket ticket,Guid id)
    {
        Authorize(user,ticket.Period);
        if(ticket.Period!=DetailPeriod)throw new WorkflowConflict("Chỉ phiếu chi tiết.");
        await using var db=open();await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,ticket.Period);var (officer,session)=Authorize(user,ticket.Period);
        var (_,head,_)=await HeldAsync(db,ticket,officer,session,clock.GetUtcNow());
        var row=await db.NativeDocuments.AsNoTracking().SingleOrDefaultAsync(x=>x.PeriodCode==ticket.Period && x.Code==head.Code && x.Revision==head.Revision && x.Id==id);
        await tx.CommitAsync();return row;
    }
    internal async Task SaveOcrAsync(ClaimsPrincipal user,WorkflowTicket ticket,Guid id,int page,string text,string tsv)
    {
        Authorize(user,ticket.Period);
        if(ticket.Period!=DetailPeriod || page is <1 or >30 || text.Length>200_000 || tsv.Length>500_000)throw new ArgumentException("OCR mẫu không hợp lệ.");
        await using var db=open();await using var tx=await db.Database.BeginTransactionAsync();
        await LockAsync(db,ticket.Period);var (officer,session)=Authorize(user,ticket.Period);var now=clock.GetUtcNow();
        var (_,head,_)=await HeldAsync(db,ticket,officer,session,now);
        if(!await db.NativeDocuments.AnyAsync(x=>x.PeriodCode==ticket.Period && x.Code==head.Code && x.Revision==head.Revision && x.Id==id))
            throw new WorkflowConflict("Chứng từ không thuộc lượt đang giữ.");
        var row=await db.NativeOcrRows.SingleOrDefaultAsync(x=>x.PeriodCode==ticket.Period && x.Code==head.Code && x.Revision==head.Revision && x.Id==id && x.Page==page);
        if(row is null){row=new(){PeriodCode=ticket.Period,Code=head.Code,Revision=head.Revision,Id=id,Page=page};db.NativeOcrRows.Add(row);}
        row.Text=text;row.Tsv=tsv;row.ReadAt=now;await db.SaveChangesAsync();await tx.CommitAsync();
    }
}
