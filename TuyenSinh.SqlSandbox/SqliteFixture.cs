using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

internal sealed record AccessSource(string Code,DateTimeOffset Created,bool Submitted);
internal sealed record DraftSource(string Code,int BaseRevision,DateTimeOffset Saved,DateTimeOffset Expires,string Payload);
internal sealed record DocumentSource(long Id,string Code,int Revision,string Kind,string Name,string Mime,DateTimeOffset Uploaded,byte[] Content,bool HasVersion);
internal sealed record OcrSource(long DocumentId,int Page,string Text,string Tsv,DateTimeOffset Read);
internal sealed record ActivitySource(long Id,string Code,int Revision,string Officer,string Action,DateTimeOffset Time);
internal sealed record SourceBundle(AdmissionWorkspace Workspace,long Version,string FileHash,List<AccessSource> Access,List<DraftSource> Drafts,
    List<DocumentSource> Documents,List<OcrSource> Ocr,List<ActivitySource> Activity);

/// <summary>Chỉ tạo và đọc fixture riêng; không cho caller chọn đường dẫn SQLite.</summary>
internal sealed class SqliteFixture : IDisposable
{
    private readonly DirectoryInfo dir=Directory.CreateTempSubdirectory("tuyensinh-v51-");
    private string PathName=>Path.Combine(dir.FullName,"fixture.sqlite3");
    private string? frozenHash;
    internal CandidateReceipt SubmittedReceipt {get;private set;}=null!;
    internal CandidateReceipt DraftReceipt {get;private set;}=null!;
    private SqliteFixture(){}
    public static SqliteFixture Create()
    {
        var fixture=new SqliteFixture();
        try {fixture.Seed();return fixture;}
        catch {fixture.Dispose();throw;}
    }

    private void Seed()
    {
        var store=new SqliteWorkspaceStore(PathName);
        var initial=store.LoadOrCreate();
        var ws=FixtureImporter.CreateFixture();
        long version=store.Save(ws,initial.Version,true);
        // Chứng từ phiên bản cũ và mới: không được tạo ApplicationVersion giả khi nhập.
        byte[] Bytes(string suffix)=>Encoding.ASCII.GetBytes("%PDF-1.4\n% TS synthetic "+suffix+"\n");
        long old=store.AddDocument(version,"HS019",1,SqliteWorkspaceStore.Kinds[0],"old-demo.pdf",Bytes("old"));
        store.SaveOcr(version,"HS019",old,1,new LocalOcrResult("OCR mẫu cũ","TSV cũ"));
        ws.Edit(ws.Find("HS019")! with {Name="Thí sinh mẫu 019 cập nhật"});version=store.Save(ws,version);
        long current=store.AddDocument(version,"HS019",2,SqliteWorkspaceStore.Kinds[1],"current-demo.pdf",Bytes("current"));
        store.SaveOcr(version,"HS019",current,2,new LocalOcrResult("OCR mẫu trang 2","TSV 2"));

        var accounts=new DemoAccounts();var portal=new CandidateWorkspace(store,accounts);
        var submitted=store.CreateCandidateAccess("0900000001");SubmittedReceipt=submitted;
        var candidate=accounts.OpenCandidateSession(submitted.Identity)!;
        var exam=Exam2026.Sample();exam.Identity="CC-MAU-WEBFIXTURE";exam.ExamNumber="SBD-MAU-WEBFIXTURE";
        var year=exam.Years[2];
        var details=new RegistrationDetails("2008-01-01",year.School,submitted.Identity.Phone,RegistrationRules.NoPriority,exam);
        var proposal=new Applicant(submitted.Identity.ApplicantId,"Thí sinh WEB giả lập","Nhóm A",year.Marks[0]!.Value,year.Marks[1]!.Value,year.Marks[2]!.Value,false,Registration:details);
        var otp=new DemoPhoneVerification();var code=otp.Issue("Demo@12345",proposal.Id,details.Phone);
        if(!otp.Confirm(code,proposal.Id,details.Phone))throw new InvalidOperationException("OTP fixture.");
        var saved=portal.Submit(candidate,version,proposal,otp);version=saved.Version;
        long document=store.AddDocument(version,proposal.Id,1,SqliteWorkspaceStore.Kinds[2],"web-demo.pdf",Bytes("web"));
        store.SaveOcr(version,proposal.Id,document,1,new LocalOcrResult("OCR mẫu WEB","TSV WEB"));

        var draftReceipt=store.CreateCandidateAccess("0900000002");DraftReceipt=draftReceipt;
        var draftActor=accounts.OpenCandidateSession(draftReceipt.Identity)!;
        var draftExam=Exam2026.Sample();draftExam.Identity="CC-MAU-DRAFT";
        portal.SaveDraft(draftActor,0,new CandidateDraft("Nháp chưa nộp","2008-01-01","Nhóm A",RegistrationRules.NoPriority,draftExam,3),null);

        var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
        var flow=new StaffReviewWorkflow(store,accounts);
        var head=flow.Load(staff).Saved.Workspace.Pending()[0];
        var revision=store.LoadOrCreate().Workspace.Find(head)!.Revision;
        var ticket=flow.Claim(staff,version,head,revision);
        flow.Renew(staff,ticket.Token);flow.Release(staff,ticket.Token);
        // Không giữ lease khi export; không còn writer hoạt động.
        SqliteConnection.ClearAllPools();frozenHash=HashFile();
    }

    private string HashFile()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(PathName)));
    public void AssertUnchanged()
    {
        if(frozenHash is null || HashFile()!=frozenHash)throw new InvalidOperationException("Đối chiếu lỗi: SQLite nguồn đã thay đổi.");
    }

    internal SqliteConnection OpenReadOnlyForWebVerification()
    {
        AssertUnchanged();
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=PathName,Mode=SqliteOpenMode.ReadOnly,Pooling=false,ForeignKeys=true}.ToString());
        try {db.Open();return db;}catch{db.Dispose();throw;}
    }

    public SourceBundle Read()
    {
        AssertUnchanged();
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=PathName,Mode=SqliteOpenMode.ReadOnly,Pooling=false,ForeignKeys=true}.ToString());
        db.Open();
        List<T> ReadRows<T>(string sql,Func<SqliteDataReader,T> map)
        {
            using var cmd=db.CreateCommand();cmd.CommandText=sql;
            using var reader=cmd.ExecuteReader();var items=new List<T>();while(reader.Read())items.Add(map(reader));return items;
        }
        static DateTimeOffset Time(string value)=>DateTimeOffset.Parse(value,CultureInfo.InvariantCulture);
        if(ReadRows("PRAGMA integrity_check",r=>r.GetString(0)).Single()!="ok" ||
            ReadRows("PRAGMA foreign_key_check",r=>r.GetString(0)).Count!=0)
            throw new InvalidOperationException("Đối chiếu lỗi: SQLite integrity/FK.");
        var source=ReadRows("SELECT version,snapshot FROM workspace WHERE id=1",r=>(Version:r.GetInt64(0),Json:r.GetString(1))).Single();
        var ws=AdmissionWorkspace.Restore(source.Json);
        if(!ws.CheckInvariant())throw new InvalidOperationException("Đối chiếu lỗi: Core invariant.");
        // Chỉ đọc các cột được phép; không truy vấn receipt_hash/phone/token/session_id/etag.
        var access=ReadRows("SELECT applicant_id,created_utc FROM candidate_access ORDER BY applicant_id",
            r=>new AccessSource(r.GetString(0),Time(r.GetString(1)),ws.Find(r.GetString(0)) is not null));
        var drafts=ReadRows("SELECT applicant_id,base_revision,saved_utc,expires_utc,payload FROM candidate_drafts ORDER BY applicant_id",
            r=>new DraftSource(r.GetString(0),r.GetInt32(1),Time(r.GetString(2)),Time(r.GetString(3)),r.GetString(4)));
        foreach(var d in drafts)
        {
            var parsed=JsonSerializer.Deserialize<CandidateDraft>(d.Payload);
            if(parsed is null || parsed.Step is <1 or >5 || d.Expires<=d.Saved || !access.Any(x=>x.Code==d.Code))
                throw new InvalidOperationException("Đối chiếu lỗi: draft fixture.");
        }
        var docs=ReadRows("SELECT id,applicant_id,revision,kind,filename,mime,uploaded_utc,content FROM documents ORDER BY id",r=>
            new DocumentSource(r.GetInt64(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetString(4),r.GetString(5),
            Time(r.GetString(6)),(byte[])r.GetValue(7),ws.Find(r.GetString(1))?.Revision==r.GetInt32(2)));
        var ocr=ReadRows("SELECT document_id,page,text,tsv,read_utc FROM ocr_results ORDER BY document_id,page",
            r=>new OcrSource(r.GetInt64(0),r.GetInt32(1),r.GetString(2),r.GetString(3),Time(r.GetString(4))));
        var activity=ReadRows("SELECT id,applicant_id,revision,officer,action,utc FROM review_activity ORDER BY id",
            r=>new ActivitySource(r.GetInt64(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetString(4),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(5))));
        if(ReadRows("SELECT count(*) FROM review_hold",r=>r.GetInt64(0)).Single()!=0)
            throw new InvalidOperationException("Đối chiếu lỗi: nguồn còn lease, không import.");
        if(docs.Any(d=>ws.Find(d.Code) is null || d.Content.Length==0 || SqliteWorkspaceStore.MimeFor(d.Name,d.Content)!=d.Mime)
            || ocr.Any(o=>!docs.Any(d=>d.Id==o.DocumentId)) || activity.Any(a=>ws.Find(a.Code) is null))
            throw new InvalidOperationException("Đối chiếu lỗi: association chứng từ/OCR/activity.");
        db.Close();AssertUnchanged();
        return new(ws,source.Version,frozenHash!,access,drafts,docs,ocr,activity);
    }

    public void Dispose()
    { SqliteConnection.ClearAllPools();if(dir.Exists)dir.Delete(true); }
}
