using System.Data.Common;
using Microsoft.Data.SqlClient;
using System.Text;
using System.Text.Json;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Incomplete form data only; contains no receipt, session, OTP or document bytes.</summary>
public sealed record CandidateDraft(string Name,string Birth,string Group,string Priority,Exam2026 Exam,int Step);
public sealed record StoredCandidateDraft(CandidateDraft Data,int BaseRevision,string Tag,DateTimeOffset SavedUtc);

public sealed partial class SqliteWorkspaceStore
{
    private const int DraftLimit=65536;
    private static readonly JsonSerializerOptions DraftJson=new(){IgnoreReadOnlyProperties=true};
    public static string SerializeDraft(CandidateDraft draft)=>JsonSerializer.Serialize(draft,DraftJson);

    private static void ValidateDraft(CandidateDraft draft)
    {
        if(draft.Step is <1 or >5 || draft.Name is null || draft.Name.Length>100 ||
           draft.Birth is null || draft.Birth.Length>32 ||
           !Labels.Groups.Contains(draft.Group) || !RegistrationRules.Priorities.Contains(draft.Priority) ||
           draft.Exam is null || draft.Exam.Years is null || draft.Exam.Years.Length!=3)
            throw new ArgumentException("Cấu trúc phiếu nháp không hợp lệ.");
        // Permit incomplete fields, but do not store real identity numbers in this demo.
        string id=draft.Exam.Identity ?? "";
        if(id.Length>64 || (!"CC-MAU-".StartsWith(id,StringComparison.Ordinal) && !id.StartsWith("CC-MAU-",StringComparison.Ordinal)))
            throw new ArgumentException("Chỉ lưu mã căn cước giả lập bắt đầu CC-MAU-.");
        foreach(var year in draft.Exam.Years)
        {
            if(year is null)throw new ArgumentException("Thiếu năm học.");
            year.ValidateShape();
        }
    }
    private static void PurgeExpiredDrafts(DbConnection c,DbTransaction t)
    {
        using var cmd=Command(c,t,"DELETE FROM candidate_drafts WHERE expires_utc<=$u",("$u",DateTimeOffset.UtcNow.ToString("O")));
        cmd.ExecuteNonQuery();
    }
    private static void RequireGrant(DbConnection c,DbTransaction t,CandidateIdentity own)
    {
        using var cmd=Command(c,t,c is SqlConnection?"SELECT COUNT_BIG(*) FROM candidate_access WHERE applicant_id=$i AND phone=$p":"SELECT count(*) FROM candidate_access WHERE applicant_id=$i AND phone=$p",("$i",own.ApplicantId),("$p",own.Phone));
        if((long)cmd.ExecuteScalar()! != 1)throw new UnauthorizedAccessException("Mã tra cứu không còn hiệu lực.");
    }
    private static int? EditableRevision(DbConnection c,DbTransaction t,string id)
    {
        using var cmd=Command(c,t,"SELECT snapshot FROM workspace WHERE id=1");
        var a=AdmissionWorkspace.Restore((string)cmd.ExecuteScalar()!).Find(id);
        return a is null?0:a.Status==FileStatus.NeedsCorrection?a.Revision:null;
    }
    private static void CheckDraftTag(DbConnection c,DbTransaction t,string id,string? expected)
    {
        using var cmd=Command(c,t,"SELECT etag FROM candidate_drafts WHERE applicant_id=$i",("$i",id));
        if(cmd.ExecuteScalar() as string != expected)
            throw new InvalidOperationException("Phiếu nháp đã thay đổi hoặc hết hạn ở phiên khác. Tải lại trang để mở bản mới nhất.");
    }
    private static void EraseDraft(DbConnection c,DbTransaction t,string id)
    {
        using var cmd=Command(c,t,"DELETE FROM candidate_drafts WHERE applicant_id=$i",("$i",id));
        cmd.ExecuteNonQuery();
    }
    internal StoredCandidateDraft? LoadDraft(CandidateIdentity own)
    {
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        RequireGrant(c,t,own);PurgeExpiredDrafts(c,t);
        int? revision=EditableRevision(c,t,own.ApplicantId);
        StoredCandidateDraft? result=null;
        using(var cmd=Command(c,t,"SELECT base_revision,etag,saved_utc,payload FROM candidate_drafts WHERE applicant_id=$i",("$i",own.ApplicantId)))
        using(var r=cmd.ExecuteReader())
        {
            if(r.Read() && revision==r.GetInt32(0))
            {
                var data=JsonSerializer.Deserialize<CandidateDraft>(r.GetString(3),DraftJson)
                    ?? throw new InvalidOperationException("Không đọc được phiếu nháp.");
                ValidateDraft(data);
                result=new(data,r.GetInt32(0),r.GetString(1),DateTimeOffset.Parse(r.GetString(2),System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        if(result is null)EraseDraft(c,t,own.ApplicantId);
        t.Commit();return result;
    }
    internal StoredCandidateDraft SaveDraft(CandidateIdentity own,int baseRevision,CandidateDraft draft,string? expectedTag)
    {
        ValidateDraft(draft);
        string payload=SerializeDraft(draft);
        if(Encoding.UTF8.GetByteCount(payload)>DraftLimit)throw new ArgumentException("Phiếu nháp vượt 64 KB.");
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        RequireGrant(c,t,own);PurgeExpiredDrafts(c,t);
        if(EditableRevision(c,t,own.ApplicantId)!=baseRevision)
            throw new InvalidOperationException("Trạng thái hồ sơ đã thay đổi. Tải lại trang trước khi sửa tiếp.");
        CheckDraftTag(c,t,own.ApplicantId,expectedTag);
        string tag=Guid.NewGuid().ToString("N");var now=DateTimeOffset.UtcNow;
        var args=new (string Key,object Value)[]{("$i",own.ApplicantId),("$r",baseRevision),("$e",tag),("$u",now.ToString("O")),("$x",now.AddDays(7).ToString("O")),("$p",payload)};
        using(var update=Command(c,t,"UPDATE candidate_drafts SET base_revision=$r,etag=$e,saved_utc=$u,expires_utc=$x,payload=$p WHERE applicant_id=$i",args))
            if(update.ExecuteNonQuery()==0)
            {using var insert=Command(c,t,"INSERT INTO candidate_drafts(applicant_id,base_revision,etag,saved_utc,expires_utc,payload) VALUES($i,$r,$e,$u,$x,$p)",args);insert.ExecuteNonQuery();}
        t.Commit();return new(draft,baseRevision,tag,now);
    }
    internal void DeleteDraft(CandidateIdentity own,string? expectedTag)
    {
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        RequireGrant(c,t,own);PurgeExpiredDrafts(c,t);CheckDraftTag(c,t,own.ApplicantId,expectedTag);
        EraseDraft(c,t,own.ApplicantId);t.Commit();
    }
}
