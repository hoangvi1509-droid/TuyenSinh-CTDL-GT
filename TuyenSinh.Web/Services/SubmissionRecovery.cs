using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record SubmissionReceipt(string Code,string Action,int Revision,DateTimeOffset Time);
internal sealed record SubmissionRequest(string Id,string Operation,string Fingerprint)
{
    public static SubmissionRequest Create(Guid? key,string operation,object payload)
    {
        if(key==Guid.Empty)throw new ArgumentException("Mã yêu cầu không hợp lệ.");
        return new((key??Guid.NewGuid()).ToString("N"),operation,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload))));
    }
}

public sealed record ReviewWork(ExtendedEvidence Form,Transcript School,PriorityCertificate Priority,
    bool HasSchool,bool HasPriority,bool Example,string Note);
public sealed record ResumedReview(string Token,ReviewWork Draft,ReviewHold Hold);

public sealed partial class SqliteWorkspaceStore
{
    private void EnsureRecovery(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.submission_receipts',N'U') IS NULL
              CREATE TABLE dbo.submission_receipts(
                seq bigint IDENTITY(1,1) PRIMARY KEY, applicant_id nvarchar(64) NOT NULL,
                request_id nvarchar(32) NOT NULL, operation nvarchar(50) NOT NULL, digest nvarchar(64) NOT NULL,
                revision int NOT NULL, utc bigint NOT NULL, UNIQUE(applicant_id,request_id));
            IF OBJECT_ID(N'dbo.review_drafts',N'U') IS NULL
              CREATE TABLE dbo.review_drafts(applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,revision int NOT NULL,
                resume_digest nvarchar(64) NOT NULL UNIQUE, payload nvarchar(max) NOT NULL CHECK(ISJSON(payload)=1),
                FOREIGN KEY(applicant_id) REFERENCES dbo.review_assignments(applicant_id) ON DELETE CASCADE);
            """:"""
            CREATE TABLE IF NOT EXISTS submission_receipts(
                seq INTEGER PRIMARY KEY AUTOINCREMENT,applicant_id TEXT NOT NULL,
                request_id TEXT NOT NULL,operation TEXT NOT NULL,digest TEXT NOT NULL,revision INTEGER NOT NULL,
                utc INTEGER NOT NULL,UNIQUE(applicant_id,request_id));
            CREATE TABLE IF NOT EXISTS review_drafts(applicant_id TEXT PRIMARY KEY REFERENCES review_assignments(applicant_id) ON DELETE CASCADE,
                revision INTEGER NOT NULL,resume_digest TEXT NOT NULL UNIQUE,payload TEXT NOT NULL);
            """);
    }

    private void InsertSubmission(DbConnection c,DbTransaction t,string id,SubmissionRequest request,int revision)
        =>Execute(c,t,"INSERT INTO submission_receipts(applicant_id,request_id,operation,digest,revision,utc) VALUES($a,$r,$o,$d,$v,$u)",
            ("$a",id),("$r",request.Id),("$o",request.Operation),("$d",request.Fingerprint),("$v",revision),("$u",reviewClock.GetUtcNow().ToUnixTimeSeconds()));

    // One consistent transaction for access, queue position, history and the latest receipt.
    internal (StoredWorkspace Saved,SubmissionReceipt? Receipt,bool AwaitingLead) CandidateSnapshot(CandidateIdentity own)
    {
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrant(c,t,own);
        var saved=ReadWorkspace(c,t);
        var receipt=ReadReceipt(c,t,own,null);
        var queued=Proposals(c,t).Any(x=>x.Code==own.ApplicantId);
        t.Commit();
        return (saved,receipt,queued);
    }

    internal SubmissionReceipt? Receipt(CandidateIdentity own,SubmissionRequest? request=null)
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrant(c,t,own);
        var result=ReadReceipt(c,t,own,request);
        t.Commit();return result;
    }
    private SubmissionReceipt? ReadReceipt(DbConnection c,DbTransaction t,CandidateIdentity own,SubmissionRequest? request)
    {
        string sql=(sqlServer?"SELECT TOP(1) ":"SELECT ")+
            "seq,operation,digest,revision,utc FROM submission_receipts WHERE applicant_id=$a AND ($r='' OR request_id=$r) ORDER BY seq DESC"+
            (sqlServer?"":" LIMIT 1");
        using var cmd=Command(c,t,sql,("$a",own.ApplicantId),("$r",request?.Id??""));
        using var row=cmd.ExecuteReader();
        if(!row.Read())return null;
        if(request is not null && (row.GetString(1)!=request.Operation || row.GetString(2)!=request.Fingerprint))
            throw new InvalidOperationException("Yêu cầu này đã được ghi với nội dung khác. Cập nhật tiến độ trước khi tiếp tục.");
        return new($"BN-{IntakeId}-{row.GetInt64(0):D6}",row.GetString(1),row.GetInt32(3),DateTimeOffset.FromUnixTimeSeconds(row.GetInt64(4)));
    }

    private static string ResumeHash(string key)
    {
        if(!Guid.TryParseExact(key,"N",out var id) || id==Guid.Empty)throw new ArgumentException("Không có mã khôi phục hợp lệ.");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }
    internal void StoreReviewDraft(string officer,string session,string token,string handle,ReviewWork draft)
    {
        draft.Form.ValidateShape();
        string json=JsonSerializer.Serialize(draft,DraftJson);
        if(draft.Note.Length>500 || Encoding.UTF8.GetByteCount(json)>DraftLimit)throw new ArgumentException("Nháp thẩm định vượt giới hạn.");
        using var c=Open();using var t=BeginStore(c);
        var lease=RequireLease(c,t,officer,session,token,reviewClock.GetUtcNow());
        var hold=lease.Hold;
        Execute(c,t,"DELETE FROM review_drafts WHERE applicant_id=$i",("$i",hold.ApplicantId));
        Execute(c,t,"INSERT INTO review_drafts(applicant_id,revision,resume_digest,payload) VALUES($i,$r,$h,$p)",
            ("$i",hold.ApplicantId),("$r",hold.Revision),("$h",ResumeHash(handle)),("$p",json));
        t.Commit();
    }

    internal ResumedReview? RestoreWork(string officer,string session,string handle,string nextHandle)
    {
        if(handle==nextHandle)throw new ArgumentException("Cần đổi mã khôi phục.");
        using var c=Open();using var t=BeginStore(c);
        RequireGrantForOfficer(c,t,officer);
        var saved=ReadWorkspace(c,t);
        var active=ActiveAssignments(c,t,saved.Workspace,reviewClock.GetUtcNow());
        var lease=active.Find(x=>x.Hold.Officer==officer && x.Session==LeaseValue(session));
        if(lease is null){t.Commit();return null;}
        var hold=lease.Hold;
        using var cmd=Command(c,t,"SELECT payload FROM review_drafts WHERE applicant_id=$i AND revision=$r AND resume_digest=$h",
            ("$i",hold.ApplicantId),("$r",hold.Revision),("$h",ResumeHash(handle)));
        if(cmd.ExecuteScalar() is not string json)return null;
        var draft=JsonSerializer.Deserialize<ReviewWork>(json,DraftJson)??throw new InvalidOperationException("Không đọc được nháp.");
        draft.Form.ValidateShape();
        draft.Form.RelationshipReviewed=false;draft.Form.OtherCertificateReviewed=false;
        string token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        Execute(c,t,"UPDATE review_assignments SET token=$t WHERE applicant_id=$i",("$t",LeaseValue(token)),("$i",hold.ApplicantId));
        Execute(c,t,"UPDATE review_drafts SET resume_digest=$h WHERE applicant_id=$i",("$h",ResumeHash(nextHandle)),("$i",hold.ApplicantId));
        t.Commit();return new(token,draft,hold);
    }
}
