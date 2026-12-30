using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;
using System.Data.Common;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record CandidateReceipt(CandidateIdentity Identity, string AccessCode);
public sealed record StoredWorkspace(long Version, AdmissionWorkspace Workspace);
public sealed record StoredDocument(long Id, string ApplicantId, int Revision, string Kind, string Name, string Mime, long Bytes, string UploadedUtc);
public sealed record DocumentContent(StoredDocument Info, byte[] Data);
public sealed record StoredOcr(string Text, string Tsv, string ReadUtc);

/// <summary>Kho cục bộ cho một chiến dịch demo. Mỗi lần ghi là một giao dịch SQLite;
/// version ngăn hai tab ghi đè bản chụp. Không dùng SQL để thay thế CTDL học phần.</summary>
public sealed partial class SqliteWorkspaceStore
{
    public const int MaxDocumentBytes = 10 * 1024 * 1024;
    public const long MaxTotalBytes = 100L * 1024 * 1024;
    public const int MaxDocuments = 200;
    public static readonly string[] Kinds = ["Bìa học bạ", "Học bạ lớp 10", "Học bạ lớp 11", "Học bạ lớp 12", "Chứng nhận gia đình liệt sĩ", "Danh sách thân nhân", "Bằng Tổ quốc ghi công", "IELTS", "Chứng từ khác"];
    private readonly string connectionString;
    private readonly bool sqlServer;
    public string Provider => sqlServer ? "SqlServer" : "Sqlite";
    private readonly TimeProvider reviewClock;
    public SqliteWorkspaceStore(string path, TimeProvider? reviewClock=null)
    {
        this.reviewClock=reviewClock??TimeProvider.System;
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        connectionString = new SqliteConnectionStringBuilder { DataSource=full, ForeignKeys=true, DefaultTimeout=5 }.ToString();
    }
    private DbConnection Open()
    {
        DbConnection c=sqlServer ? new SqlConnection(connectionString) : new SqliteConnection(connectionString);
        if(IntakeId>0)Scopes.Add(c,new(IntakeId));
        try{c.Open();return c;}catch{c.Dispose();throw;}
    }
    private static DbCommand Command(DbConnection c, DbTransaction t, string sql, params (string Key, object Value)[] args)
    {
        var cmd=c.CreateCommand();cmd.Transaction=t;
        sql=ScopeSql(c,sql);
        bool server=c is SqlConnection;
        cmd.CommandText=server?Regex.Replace(sql,@"\$[A-Za-z][A-Za-z0-9_]*",m=>"@"+m.Value[1..]):sql;
        foreach(var arg in args)
        {
            var p=cmd.CreateParameter();p.ParameterName=server?"@"+arg.Key[1..]:arg.Key;p.Value=arg.Value;cmd.Parameters.Add(p);
        }
        return cmd;
    }
    public const string Schema = """
        CREATE TABLE IF NOT EXISTS workspace (
            id INTEGER PRIMARY KEY CHECK(id=1), version INTEGER NOT NULL CHECK(version>=1), snapshot TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS candidate_access (
            applicant_id TEXT PRIMARY KEY, phone TEXT NOT NULL,
            receipt_hash TEXT NOT NULL UNIQUE CHECK(length(receipt_hash)=64),
            created_utc TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS candidate_drafts (
            applicant_id TEXT PRIMARY KEY REFERENCES candidate_access(applicant_id) ON DELETE CASCADE,
            base_revision INTEGER NOT NULL CHECK(base_revision>=0),
            etag TEXT NOT NULL CHECK(length(etag)=32),
            saved_utc TEXT NOT NULL, expires_utc TEXT NOT NULL,
            payload TEXT NOT NULL CHECK(length(CAST(payload AS BLOB))<=65536)
        );
        CREATE INDEX IF NOT EXISTS idx_candidate_drafts_expiry ON candidate_drafts(expires_utc);
        CREATE TABLE IF NOT EXISTS review_hold (
            id INTEGER PRIMARY KEY CHECK(id=1), applicant_id TEXT NOT NULL, revision INTEGER NOT NULL CHECK(revision>=1),
            officer TEXT NOT NULL, session_id TEXT NOT NULL, token TEXT NOT NULL CHECK(length(token)=64), until_utc INTEGER NOT NULL
        );
        CREATE TABLE IF NOT EXISTS review_activity (
            id INTEGER PRIMARY KEY AUTOINCREMENT, applicant_id TEXT NOT NULL, revision INTEGER NOT NULL,
            officer TEXT NOT NULL, action TEXT NOT NULL, utc INTEGER NOT NULL
        );
        CREATE TABLE IF NOT EXISTS documents (
            id INTEGER PRIMARY KEY AUTOINCREMENT, applicant_id TEXT NOT NULL, revision INTEGER NOT NULL CHECK(revision>=1),
            kind TEXT NOT NULL, filename TEXT NOT NULL, mime TEXT NOT NULL, uploaded_utc TEXT NOT NULL,
            content BLOB NOT NULL CHECK(length(content) BETWEEN 1 AND 10485760)
        );
        CREATE INDEX IF NOT EXISTS idx_documents_applicant ON documents(applicant_id, revision);
        CREATE TABLE IF NOT EXISTS review_basis(
            round_id INTEGER NOT NULL, applicant_id TEXT NOT NULL, revision INTEGER NOT NULL,
            field_id TEXT NOT NULL, document_id INTEGER NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
            page_no INTEGER NOT NULL CHECK(page_no BETWEEN 1 AND 30), PRIMARY KEY(round_id,field_id));
        CREATE TABLE IF NOT EXISTS ocr_results (
            document_id INTEGER NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
            page INTEGER NOT NULL CHECK(page BETWEEN 1 AND 30), text TEXT NOT NULL, tsv TEXT NOT NULL, read_utc TEXT NOT NULL,
            PRIMARY KEY(document_id,page)
        );
        """;
    // The first operation on a new instance still verifies/creates its schema.
    // Never cache rows, authorization decisions, mutable workspaces or credentials.
    private volatile bool initialized;
    private void EnsureReady()
    {
        if(!initialized)_=LoadOrCreate();
    }
    public StoredWorkspace LoadOrCreate()
    {
        using var c=Open();using var t=BeginStore(c);
        var saved=Initialize(c,t);
        t.Commit();initialized=true;return saved;
    }
    private StoredWorkspace Initialize(DbConnection c,DbTransaction t)
    {
        using(var cmd=Command(c,t,sqlServer?SqlServerSchema:Schema))cmd.ExecuteNonQuery();
        EnsureAssignments(c,t);
        EnsureWaiters(c,t);
        EnsureApproval(c,t);
        EnsureAppeals(c,t);
        EnsureRecovery(c,t);
        EnsureDuplicateChecks(c,t);
        EnsureSelection(c,t);
        EnsureRounds(c,t);
        if(IntakeId==0)EnsureDirectory(c,t,sqlServer);
        PurgeExpiredDrafts(c,t);
        StoredWorkspace? stored=null;
        string? original=null;
        using(var cmd=Command(c,t,"SELECT version,snapshot FROM workspace WHERE id=1"))
        using(var reader=cmd.ExecuteReader())
        {
            if(reader.Read()){original=reader.GetString(1);stored=new(reader.GetInt64(0),AdmissionWorkspace.Restore(original));}
        }
        if(stored is null)
        {
            if(sqlServer && SchemaVersion(c,t)==2)throw new InvalidOperationException("Kho SQL v2 thiếu workspace.");
            var sample=IntakeId==0?AdmissionWorkspace.Sample():new AdmissionWorkspace();
            using(var cmd=Command(c,t,"INSERT INTO workspace(id,version,snapshot) VALUES(1,1,$s)",("$s",sample.SnapshotJson())))cmd.ExecuteNonQuery();
            stored=new(1,sample);
        }
        if(sqlServer)
        {
            int schema=SchemaVersion(c,t);
            if(original is not null && HasLegacyRanking(original))UpgradeRanking(c,t,original,stored.Workspace,schema==2);
            if(schema==1)UpgradeRelational(c,t,stored.Workspace);
            stored=ReadWorkspace(c,t);
        }
        return stored;
    }
    // A receipt is a random 128-bit secret, kept separate from the visible applicant ID.
    // Only its hash is persisted. This table is additive; old records get no invented receipt.
    private static string HashReceipt(string code)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)));
    public CandidateReceipt CreateCandidateAccess(string phone)
    {
        if(!RegistrationRules.IsDemoPhone(phone))throw new ArgumentException("Chỉ chọn số điện thoại mẫu.");
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        RequireWindow(c,t);
        var ticket=CreateAccess(c,t,phone);
        t.Commit();return ticket;
    }
    private CandidateReceipt CreateAccess(DbConnection c,DbTransaction t,string phone)
    {
        using(var limit=Command(c,t,"SELECT "+(sqlServer?"COUNT_BIG(*)":"count(*)")+" FROM candidate_access"))
            if((long)limit.ExecuteScalar()!>=500)throw new InvalidOperationException("Kho thử nghiệm đã đạt giới hạn.");
        string id="WEB-"+Convert.ToHexString(RandomNumberGenerator.GetBytes(10));
        var snapshot=ReadWorkspace(c,t).Workspace;
        if(snapshot.Find(id) is not null)throw new InvalidOperationException("Không tạo được mã mới. Thử lại.");
        string code=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        using(var cmd=Command(c,t,"INSERT INTO candidate_access(applicant_id,phone,receipt_hash,created_utc) VALUES($i,$p,$h,$u)",("$i",id),("$p",phone),("$h",HashReceipt(code)),("$u",DateTimeOffset.UtcNow.ToString("O"))))cmd.ExecuteNonQuery();
        return new(new(id,phone),code);
    }
    public CandidateIdentity? ResolveCandidateAccess(string rawCode)=>ResolveCandidateAccess(rawCode,out _);
    internal CandidateIdentity? ResolveCandidateAccess(string rawCode,out string? stamp)
    {
        stamp=null;
        string code=rawCode.Trim().ToUpperInvariant();
        if(code.Length!=32 || !code.All(Uri.IsHexDigit))return null;
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        using var cmd=Command(c,t,"SELECT applicant_id,phone FROM candidate_access WHERE receipt_hash=$h",("$h",HashReceipt(code)));
        using var r=cmd.ExecuteReader();
        CandidateIdentity? result=r.Read()?new(r.GetString(0),r.GetString(1)):null;
        r.Close();t.Commit();if(result is not null)stamp=HashReceipt(code);return result;
    }
    public bool HasCandidateAccess(CandidateIdentity own)
    {
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        using var cmd=Command(c,t,"SELECT "+(sqlServer?"COUNT_BIG(*)":"count(*)")+" FROM candidate_access WHERE applicant_id=$i AND phone=$p",("$i",own.ApplicantId),("$p",own.Phone));
        bool result=(long)cmd.ExecuteScalar()! == 1;t.Commit();return result;
    }
    private static string RequireVersion(DbConnection c, DbTransaction t,long version)
    {
        var saved=ReadWorkspace(c,t);
        if(saved.Version!=version)throw new InvalidOperationException("Dữ liệu đã thay đổi ở tab khác. Tải lại trang trước khi tiếp tục; xuất JSON nếu cần giữ thay đổi cục bộ.");
        return saved.Workspace.SnapshotJson();
    }
    public long Save(AdmissionWorkspace workspace,long expectedVersion,bool reset=false)
        => SaveCore(workspace,expectedVersion,reset,null,null);
    internal long SaveCandidate(AdmissionWorkspace workspace,long expectedVersion,CandidateIdentity own,string? draftTag,SubmissionRequest request)
        => SaveCore(workspace,expectedVersion,false,own,draftTag,request);
    private long SaveCore(AdmissionWorkspace workspace,long expectedVersion,bool reset,CandidateIdentity? own,string? draftTag,SubmissionRequest? request=null)
    {
        if(!workspace.CheckInvariant())throw new InvalidOperationException("Không lưu bản chụp vi phạm bất biến.");
        string snapshot=workspace.SnapshotJson();
        // Kiểm tra bản chụp có thể phục dựng trước khi commit.
        _=AdmissionWorkspace.Restore(snapshot);
        using var c=Open();using var t=BeginStore(c);
        var previous=AdmissionWorkspace.Restore(RequireVersion(c,t,expectedVersion));
        if(workspace.All().Any(a=>previous.Find(a.Id) is null))RequireWindow(c,t);
        if(own is not null){RequireGrant(c,t,own);RequireApprovedIdentity(c,t,own,workspace.Find(own.ApplicantId)?.Registration?.Form2026?.Identity);PurgeExpiredDrafts(c,t);CheckDraftTag(c,t,own.ApplicantId,draftTag);EraseDraft(c,t,own.ApplicantId);}
        WriteSnapshot(c,t,previous,workspace,snapshot,expectedVersion,reset,own,request);
        t.Commit();
        if(reset || request is not null)notices.Changed(IntakeId,reset:reset);
        return checked(expectedVersion+1);
    }

    // New applicants share a queue, not a draft. Read the queue after obtaining the writer lock.
    internal SubmissionReceipt SubmitFirst(CandidateIdentity own,SubmissionRequest request,Applicant proposed,
        DemoPhoneVerification otp,string? draftTag,Action authorize)
    {
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        authorize();
        RequireGrant(c,t,own);
        RequireApprovedIdentity(c,t,own,proposed.Registration?.Form2026?.Identity);
        if(ReadReceipt(c,t,own,request) is { } replay){t.Commit();return replay;}
        var current=ReadWorkspace(c,t);
        if(current.Workspace.Find(own.ApplicantId) is not null)
            throw new InvalidOperationException("Hồ sơ đã được nộp. Cập nhật tiến độ trước khi tiếp tục.");
        RequireWindow(c,t);
        PurgeExpiredDrafts(c,t);
        CheckDraftTag(c,t,own.ApplicantId,draftTag);
        var next=AdmissionWorkspace.Restore(current.Workspace.SnapshotJson());
        next.SubmitRegistration(proposed,otp);
        if(!next.CheckInvariant())throw new InvalidOperationException("Hàng chờ không hợp lệ.");
        var snapshot=next.SnapshotJson();
        _=AdmissionWorkspace.Restore(snapshot);
        EraseDraft(c,t,own.ApplicantId);
        WriteSnapshot(c,t,current.Workspace,next,snapshot,current.Version,false,own,request);
        var receipt=ReadReceipt(c,t,own,request)??throw new InvalidOperationException("Chưa thể xác nhận biên nhận.");
        t.Commit();
        notices.Changed(IntakeId);
        return receipt;
    }

    private void WriteSnapshot(DbConnection c,DbTransaction t,AdmissionWorkspace previous,AdmissionWorkspace workspace,
        string snapshot,long expectedVersion,bool reset,CandidateIdentity? own,SubmissionRequest? request)
    {
        if(reset){Execute(c,t,"DELETE FROM candidate_roster WHERE intake_id=$i",("$i",IntakeId));using var erase=Command(c,t,"DELETE FROM selection_notices; DELETE FROM selection_runs; DELETE FROM selection_choices; DELETE FROM appeal_cases; DELETE FROM edit_history; DELETE FROM submission_receipts; DELETE FROM review_hold; DELETE FROM review_assignments; DELETE FROM review_waiters; DELETE FROM review_opinions; DELETE FROM duplicate_checks; DELETE FROM review_activity; DELETE FROM documents; DELETE FROM candidate_access;");erase.ExecuteNonQuery();}
        else
        {
            ProtectAssignments(c,t,previous,workspace,checked(expectedVersion+1));
            SaveEdits(c,t,previous,workspace,own is not null);
        }
        using var cmd=Command(c,t,"UPDATE workspace SET version=version+1,snapshot=$s WHERE id=1 AND version=$v",("$s",snapshot),("$v",expectedVersion));
        if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Xung đột phiên bản dữ liệu.");
        if(sqlServer)WriteRelational(c,t,workspace,reset);
        if(own is not null && request is not null)
            InsertSubmission(c,t,own.ApplicantId,request,workspace.Find(own.ApplicantId)!.Revision);
    }
    private static Applicant RequireApplicant(DbConnection c,DbTransaction t,long version,string id)
        => AdmissionWorkspace.Restore(RequireVersion(c,t,version)).Find(id) ?? throw new InvalidOperationException("Hồ sơ chưa được lưu.");
    public static string MimeFor(string name,byte[] bytes)
    {
        string ext=Path.GetExtension(name).ToLowerInvariant();var b=bytes.AsSpan();
        if(ext==".pdf" && b.StartsWith("%PDF-"u8))return "application/pdf";
        if(ext==".png" && b.StartsWith(new byte[]{137,80,78,71,13,10,26,10}))return "image/png";
        if((ext is ".jpg" or ".jpeg") && b.StartsWith(new byte[]{255,216,255}))return "image/jpeg";
        if(ext==".webp" && b.Length>=12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8))return "image/webp";
        throw new ArgumentException("Định dạng hoặc chữ ký đầu tệp không hợp lệ. Chỉ nhận PDF/JPG/PNG/WebP.");
    }
    public long AddDocument(long version,string applicantId,int revision,string kind,string name,byte[] data)
    {
        using var c=Open();using var t=BeginStore(c);var a=RequireApplicant(c,t,version,applicantId);
        long id=InsertDocument(c,t,a,revision,kind,name,data);
        t.Commit();
        return id;
    }

    // Import only missing kinds on the candidate's own current revision. A failure,
    // including reaching the quota, rolls back every insert in this batch.
    internal int AddPracticePictures(CandidateIdentity own,long version,int revision)
    {
        using var c=Open();
        using var t=BeginStore(c);
        RequireGrant(c,t,own);
        var applicant=RequireApplicant(c,t,version,own.ApplicantId);
        if(applicant.Revision!=revision || applicant.Status!=FileStatus.Pending ||
           PracticeProfiles.Identify(applicant) is not PracticeCase sample)
            throw new InvalidOperationException("Chỉ thêm bộ ảnh cho phiếu thực hành đang chờ thẩm định.");
        var existing=new List<string>();
        using(var find=Command(c,t,"SELECT kind FROM documents WHERE applicant_id=$a AND revision=$r",
            ("$a",applicant.Id),("$r",revision)))
        using(var reader=find.ExecuteReader())
            while(reader.Read())existing.Add(reader.GetString(0));
        int count=0;
        foreach(var picture in PracticeProfiles.Pictures(sample))
        {
            if(existing.Contains(picture.Kind))continue;
            InsertDocument(c,t,applicant,revision,picture.Kind,picture.Name,picture.Bytes);
            count++;
        }
        t.Commit();
        return count;
    }

    private long InsertDocument(DbConnection c,DbTransaction t,Applicant a,int revision,string kind,string name,byte[] data)
    {
        if(data.Length is <1 or >MaxDocumentBytes)throw new ArgumentException("Tệp tối đa 10 MB.");
        bool known=false;foreach(var k in Kinds)if(k==kind)known=true;
        if(!known)throw new ArgumentException("Chọn loại chứng từ.");
        name=Path.GetFileName(name.Replace('\\','/'));if(string.IsNullOrWhiteSpace(name)||name.Length>180)throw new ArgumentException("Tên tệp không hợp lệ.");
        foreach(char ch in name)if(char.IsControl(ch))throw new ArgumentException("Tên tệp không hợp lệ.");
        string mime=MimeFor(name,data);
        if(a.Revision!=revision || a.Status is FileStatus.Verified or FileStatus.Archived)throw new InvalidOperationException("Chỉ đính kèm vào phiên bản phiếu hiện hành đang chờ hoặc cần bổ sung.");
        using(var limits=Command(c,t,sqlServer?"SELECT COUNT_BIG(*),COALESCE(SUM(CONVERT(bigint,DATALENGTH(content))),0) FROM documents":"SELECT count(*),coalesce(sum(length(content)),0) FROM documents"))
        using(var r=limits.ExecuteReader()) {r.Read();if(r.GetInt64(0)>=MaxDocuments||r.GetInt64(1)+data.Length>MaxTotalBytes)throw new InvalidOperationException("Kho demo đã đạt giới hạn 200 tệp hoặc 100 MB.");}
        string insert=sqlServer?
            "INSERT INTO documents(applicant_id,revision,kind,filename,mime,uploaded_utc,content) OUTPUT INSERTED.id VALUES($a,$r,$k,$n,$m,$u,$b)":
            "INSERT INTO documents(applicant_id,revision,kind,filename,mime,uploaded_utc,content) VALUES($a,$r,$k,$n,$m,$u,$b) RETURNING id";
        using var cmd=Command(c,t,insert,("$a",a.Id),("$r",revision),("$k",kind),("$n",name),("$m",mime),("$u",DateTimeOffset.UtcNow.ToString("O")),("$b",data));
        return (long)cmd.ExecuteScalar()!;
    }
    private string Metadata=>sqlServer?"id,applicant_id,revision,kind,filename,mime,CONVERT(bigint,DATALENGTH(content)),uploaded_utc":"id,applicant_id,revision,kind,filename,mime,length(content),uploaded_utc";
    private static StoredDocument Info(DbDataReader r)=>new(r.GetInt64(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetInt64(6),r.GetString(7));
    private Applicant ViewApplicant(DbConnection c,DbTransaction t,long version,string id)
    {
        var saved=ReadWorkspace(c,t);
        if(version!=saved.Version && (version>saved.Version || !Leases(c,t).Exists(l=>l.Hold.ApplicantId==id &&
            l.MinimumVersion<=version && l.Hold.Until>reviewClock.GetUtcNow() && Pending(saved.Workspace,l.Hold))))
            throw new InvalidOperationException("Dữ liệu đã đổi. Hãy cập nhật phân công hoặc nạp lại tiến độ.");
        return saved.Workspace.Find(id)??throw new InvalidOperationException("Không tìm thấy hồ sơ.");
    }
    public List<StoredDocument> Documents(long version,string applicantId)
    {
        using var c=Open();using var t=BeginStore(c);var a=ViewApplicant(c,t,version,applicantId);
        var result=new List<StoredDocument>();using var cmd=Command(c,t,$"SELECT {Metadata} FROM documents WHERE applicant_id=$a ORDER BY id DESC",("$a",a.Id));
        using(var r=cmd.ExecuteReader())while(r.Read())result.Add(Info(r));t.Commit();return result;
    }
    public DocumentContent GetDocument(long version,string applicantId,long id)
    {
        using var c=Open();using var t=BeginStore(c);var a=ViewApplicant(c,t,version,applicantId);
        using var cmd=Command(c,t,$"SELECT {Metadata},content FROM documents WHERE applicant_id=$a AND id=$id",("$a",a.Id),("$id",id));
        using var r=cmd.ExecuteReader();if(!r.Read())throw new InvalidOperationException("Không tìm thấy tệp trong hồ sơ này.");
        var result=new DocumentContent(Info(r),(byte[])r.GetValue(8));r.Close();t.Commit();return result;
    }
    private static void RequireDocument(DbConnection c,DbTransaction t,long version,string applicantId,long id,int page)
    {
        var a=RequireApplicant(c,t,version,applicantId);
        using var cmd=Command(c,t,"SELECT mime FROM documents WHERE applicant_id=$a AND id=$id",("$a",a.Id),("$id",id));
        string mime=cmd.ExecuteScalar() as string ?? throw new InvalidOperationException("Không tìm thấy tệp.");
        if(page is <1 or >30 || (mime!="application/pdf"&&page!=1))throw new ArgumentException("Trang OCR không hợp lệ.");
    }
    public void SaveOcr(long version,string applicantId,long id,int page,LocalOcrResult result)
    {
        if(result.Text.Length>40000||result.Tsv.Length>2_000_000)throw new ArgumentException("Kết quả OCR vượt giới hạn.");
        using var c=Open();using var t=BeginStore(c);RequireDocument(c,t,version,applicantId,id,page);
        using(var quota=Command(c,t,sqlServer?
            "SELECT COALESCE(SUM(CONVERT(bigint,DATALENGTH(CONVERT(varchar(max),[text] COLLATE Latin1_General_100_BIN2_UTF8)))+CONVERT(bigint,DATALENGTH(CONVERT(varchar(max),tsv COLLATE Latin1_General_100_BIN2_UTF8)))),0) FROM ocr_results WHERE NOT(document_id=$id AND page=$p)":
            "SELECT coalesce(sum(length(CAST(text AS BLOB))+length(CAST(tsv AS BLOB))),0) FROM ocr_results WHERE NOT(document_id=$id AND page=$p)",("$id",id),("$p",page)))
        {if((long)quota.ExecuteScalar()!+System.Text.Encoding.UTF8.GetByteCount(result.Text)+System.Text.Encoding.UTF8.GetByteCount(result.Tsv)>50L*1024*1024)throw new InvalidOperationException("Kho OCR đã đạt giới hạn 50 MB.");}
        string now=DateTimeOffset.UtcNow.ToString("O");
        var args=new (string Key,object Value)[]{("$id",id),("$p",page),("$x",result.Text),("$s",result.Tsv),("$u",now)};
        using var update=Command(c,t,"UPDATE ocr_results SET [text]=$x,tsv=$s,read_utc=$u WHERE document_id=$id AND page=$p",args);
        if(update.ExecuteNonQuery()==0)
        {using var insert=Command(c,t,"INSERT INTO ocr_results(document_id,page,[text],tsv,read_utc) VALUES($id,$p,$x,$s,$u)",args);insert.ExecuteNonQuery();}
        t.Commit();
    }
    public StoredOcr? GetOcr(long version,string applicantId,long id,int page)
    {
        using var c=Open();using var t=BeginStore(c);RequireDocument(c,t,version,applicantId,id,page);
        using var cmd=Command(c,t,"SELECT [text],tsv,read_utc FROM ocr_results WHERE document_id=$id AND page=$p",("$id",id),("$p",page));
        using var r=cmd.ExecuteReader();StoredOcr? result=r.Read()?new(r.GetString(0),r.GetString(1),r.GetString(2)):null;r.Close();t.Commit();return result;
    }
}
