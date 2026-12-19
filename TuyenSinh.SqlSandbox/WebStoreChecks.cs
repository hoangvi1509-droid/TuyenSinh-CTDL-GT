using Microsoft.Data.SqlClient;
using System.Text;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

internal static class WebStoreChecks
{
    private static void Require(bool ok,string what)
    {if(!ok)throw new InvalidOperationException("Đối chiếu lỗi: SQL Web "+what);}
    private static void Reject<T>(Action action) where T:Exception
    {try{action();}catch(T){return;}Require(false,"expected "+typeof(T).Name);}
    private static async Task<string> NewDatabase(string master)
    {
        string name="TuyenSinhWebDemo_"+Guid.NewGuid().ToString("N");
        await using var c=new SqlConnection(master);await c.OpenAsync();
        await using var cmd=c.CreateCommand();
        // Identifier generated entirely here, never supplied by a caller.
        cmd.CommandText="CREATE DATABASE ["+name+"]";await cmd.ExecuteNonQueryAsync();
        return name;
    }
    private static string Target(string master,string name)
    {var b=new SqlConnectionStringBuilder(master){InitialCatalog=name};return b.ConnectionString;}

    internal static async Task RunAsync(string master)
    {
        var name=await NewDatabase(master);var target=Target(master,name);
        Reject<InvalidOperationException>(()=>SqliteWorkspaceStore.ForSqlServer(master));
        var store=SqliteWorkspaceStore.ForSqlServer(target);
        Require(store.Provider=="SqlServer","provider");
        var old=store.LoadOrCreate();Require(old.Workspace.All().Count==36,"sample");
        var empty=store.Save(new AdmissionWorkspace(),old.Version,true);
        var reopened=SqliteWorkspaceStore.ForSqlServer(target);
        Require(reopened.LoadOrCreate().Version==empty && reopened.LoadOrCreate().Workspace.All().Count==0,"reopen persisted snapshot");
        var accounts=new DemoAccounts();var portal=new CandidateWorkspace(store,accounts);
        var receipt=store.CreateCandidateAccess("0900000001");var r2=reopened.CreateCandidateAccess("0900000002");
        Require(reopened.ResolveCandidateAccess(receipt.AccessCode)==receipt.Identity && reopened.ResolveCandidateAccess(receipt.Identity.ApplicantId) is null,"persistent receipt");
        var ca=accounts.OpenCandidateSession(receipt.Identity)!;var cb=accounts.OpenCandidateSession(r2.Identity)!;
        var f=Exam2026.Sample();f.Identity="CC-MAU-SQLWEB";var y=f.Years[2];
        var a=new Applicant(receipt.Identity.ApplicantId,"Thí sinh Web SQL mẫu","Nhóm A",y.Marks[0]!.Value,y.Marks[1]!.Value,y.Marks[2]!.Value,false,
            Registration:new("2008-01-01",y.School,receipt.Identity.Phone,RegistrationRules.NoPriority,f));
        var draft=new CandidateDraft(a.Name,a.Registration!.BirthDate,a.Group,a.Registration.Priority,f,3);
        var d=portal.SaveDraft(ca,0,draft,null);var newPortal=new CandidateWorkspace(reopened,accounts);
        Require(newPortal.LoadDraft(ca)?.Tag==d.Tag && newPortal.LoadDraft(cb) is null,"draft persistence/scope");
        var d2=newPortal.SaveDraft(ca,0,draft with {Step=4},d.Tag);
        Reject<InvalidOperationException>(()=>portal.SaveDraft(ca,0,draft,d.Tag));
        var otp=new DemoPhoneVerification();var code=otp.Issue("Demo@12345",a.Id,a.Registration.Phone);
        Require(otp.Confirm(code,a.Id,a.Registration.Phone),"OTP");
        var view=portal.Submit(ca,empty,a,otp,d2.Tag);
        Require(view.Applicant?.Id==a.Id && newPortal.LoadDraft(ca) is null && newPortal.Load(cb).Applicant is null,"candidate submit/draft");
        Reject<InvalidOperationException>(()=>store.Save(old.Workspace,old.Version));
        byte[] bytes=OcrFixturePdf();
        long id=store.AddDocument(view.Version,a.Id,1,SqliteWorkspaceStore.Kinds[0],"mau.pdf",bytes);
        Require(reopened.Documents(view.Version,a.Id).Single().Id==id && reopened.GetDocument(view.Version,a.Id,id).Data.SequenceEqual(bytes),"BLOB identity and read");
        Reject<InvalidOperationException>(()=>reopened.GetDocument(view.Version,r2.Identity.ApplicantId,id));
        if(Environment.GetEnvironmentVariable("TUYENSINH_OCR_ENGINE_TEST")=="1")
        {
            var ocr=new LocalOcrService(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
            var recognized=await ocr.ReadStoredAsync(reopened.GetDocument(view.Version,a.Id,id),1,CancellationToken.None);
            Require(recognized.Text.Contains("DEMO",StringComparison.OrdinalIgnoreCase) &&
                recognized.Text.Contains("2026",StringComparison.Ordinal) && recognized.Tsv.Length>0,"Tesseract/Poppler actual PDF");
            store.SaveOcr(view.Version,a.Id,id,1,recognized);
            Require(reopened.GetOcr(view.Version,a.Id,id,1)?.Text==recognized.Text,"actual OCR persisted");
            Console.WriteLine("PASS real OCR engine: synthetic PDF -> Poppler -> Tesseract -> SQL BLOB/OCR");
        }
        store.SaveOcr(view.Version,a.Id,id,1,new LocalOcrResult("Chữ mẫu","TSV mẫu"));
        reopened.SaveOcr(view.Version,a.Id,id,1,new LocalOcrResult("Cập nhật mẫu","TSV 2"));
        Require(store.GetOcr(view.Version,a.Id,id,1)?.Text=="Cập nhật mẫu","OCR update and quota query");
        var staff=accounts.SignIn("canbo","CanBo!Demo22")!;var staff2=accounts.SignIn("canbo2","CanBo2!Demo22")!;
        var one=new StaffReviewWorkflow(store,accounts);var two=new StaffReviewWorkflow(reopened,accounts);
        ReviewTicket? Claim(StaffReviewWorkflow flow,System.Security.Claims.ClaimsPrincipal actor)
        {try{return flow.Claim(actor,view.Version,a.Id,1);}catch(InvalidOperationException){return null;}}
        var race=await Task.WhenAll(Task.Run(()=>Claim(one,staff)),Task.Run(()=>Claim(two,staff2)));
        Require(race.Count(x=>x is not null)==1,"concurrent claim");
        var ticket=race[0]??race[1]!;var winner=race[0] is null?staff2:staff;var loser=race[0] is null?staff:staff2;
        Require(two.Load(winner,ticket.Token).OwnsHold && !two.Load(loser,ticket.Token).OwnsHold,"lease scope");
        await using(var db=new SqlConnection(target))
        {
            await db.OpenAsync();await using var cmd=db.CreateCommand();
            cmd.CommandText="SELECT session_id,token FROM dbo.review_hold";
            await using var reader=await cmd.ExecuteReaderAsync();
            Require(await reader.ReadAsync() && reader.GetString(1)!=ticket.Token && reader.GetString(0)!=winner.FindFirst(AdmissionRoles.SessionClaim)!.Value,"SQL lease secrets hashed");
        }
        var result=one.Complete(winner,view.Version,ticket.Token,a.Id,1,new ReviewDocuments(null,null),"Thiếu học bạ mẫu");
        Require(result.Applicant.Status==FileStatus.NeedsCorrection && result.Saved.Workspace.Pending().Length==0,"review result");
        Reject<InvalidOperationException>(()=>two.Complete(winner,view.Version,ticket.Token,a.Id,1,null,null));
        var supplemented=portal.Supplement(ca,result.Saved.Version,"Bổ sung mẫu");
        Require(supplemented.Applicant?.Revision==1 && supplemented.QueuePosition==1,"supplement same revision");
        var again=one.Claim(winner,supplemented.Version,a.Id,1);
        var needs=one.Complete(winner,supplemented.Version,again.Token,a.Id,1,new ReviewDocuments(null,null),"Cần chỉnh phiếu mẫu");
        var revised=a with {Name="Thí sinh Web SQL chỉnh sửa"};
        var otp2=new DemoPhoneVerification();var code2=otp2.Issue("Demo@12345",a.Id,a.Registration.Phone);
        Require(otp2.Confirm(code2,a.Id,a.Registration.Phone),"OTP revision");
        var corrected=portal.Submit(ca,needs.Saved.Version,revised,otp2);
        Require(corrected.Applicant?.Revision==2 && corrected.QueuePosition==1,"new revision tail");
        await using(var db=new SqlConnection(target))
        {
            await db.OpenAsync();
            async Task<long> Count(string sql){await using var cmd=db.CreateCommand();cmd.CommandText=sql;return Convert.ToInt64(await cmd.ExecuteScalarAsync());}
            Require(await Count("SELECT COUNT_BIG(*) FROM dbo.rel_versions")==2 &&
                await Count("SELECT COUNT_BIG(*) FROM dbo.rel_academic_scores")==240 &&
                await Count("SELECT COUNT_BIG(*) FROM dbo.rel_fifo WHERE revision=2")==1 &&
                await Count("SELECT COUNT_BIG(*) FROM dbo.rel_reviews WHERE revision=1")==2 &&
                await Count("SELECT COUNT_BIG(*) FROM dbo.rel_document_versions WHERE has_version_snapshot=1 AND revision=1")==1 &&
                await Count("SELECT COUNT_BIG(*) FROM dbo.ts_web_marker WHERE schema_version=2")==1,"relational versions and foreign links");
            // Deliberately tamper with current relational data and prove the app refuses rather than falls back.
            await using(var cmd=db.CreateCommand())
            {cmd.CommandText="UPDATE dbo.rel_academic_scores SET score=0 WHERE revision=2 AND grade=12 AND term=0 AND subject_id=1";await cmd.ExecuteNonQueryAsync();}
            Reject<InvalidDataException>(()=>store.LoadOrCreate());
            await using(var cmd=db.CreateCommand())
            {
                cmd.CommandText="UPDATE dbo.rel_academic_scores SET score=@score WHERE revision=2 AND grade=12 AND term=0 AND subject_id=1";
                cmd.Parameters.AddWithValue("@score",revised.Score1);await cmd.ExecuteNonQueryAsync();
            }
            Require(store.LoadOrCreate().Workspace.Find(a.Id)?.Revision==2,"restored relational parity");
        }
        var reset=reopened.Save(new AdmissionWorkspace(),corrected.Version,true);
        Require(store.ResolveCandidateAccess(receipt.AccessCode) is null && store.LoadOrCreate().Version==reset,"reset grants and store");
        Console.WriteLine("PASS SQL Web relational provider: reopen, receipt, draft CAS, OTP, BLOB/OCR upsert, concurrent staff, hashed lease, review, supplement, reset");
        await VerifyRc5Upgrade(master);
        // Separate fresh database for actual Web HTTP test. No SQLite fallback.
        Console.WriteLine("WEB_HTTP_DB="+await NewDatabase(master));
    }
    // Tiny deterministic valid PDF, no real applicant data or external asset.
    private static byte[] OcrFixturePdf()
    {
        string stream="BT /F1 36 Tf 60 670 Td (DEMO TRANSCRIPT 2026) Tj ET";
        string[] objects=[
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {stream.Length} >>\nstream\n{stream}\nendstream"];
        var pdf=new StringBuilder("%PDF-1.4\n");var offsets=new List<int>();
        for(int i=0;i<objects.Length;i++)
        {offsets.Add(pdf.Length);pdf.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n");}
        int xref=pdf.Length;pdf.Append($"xref\n0 {objects.Length+1}\n0000000000 65535 f \n");
        foreach(int offset in offsets)pdf.Append(offset.ToString("D10",System.Globalization.CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Length+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
    private static async Task VerifyRc5Upgrade(string master)
    {
        var name=await NewDatabase(master);var target=Target(master,name);
        var store=SqliteWorkspaceStore.ForSqlServer(target);
        // Construct the RC5 v1 layout without calling RC6 initialization. It is a disposable fixture.
        var field=typeof(SqliteWorkspaceStore).GetField("SqlServerSchema",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!;
        var oldSchema=(string)field.GetRawConstantValue()!;
        var invalid=new AdmissionWorkspace();invalid.Add(new Applicant("DEMO-BAD","Mẫu sai độ chính xác","Nhóm A",0.123456789m,8,9,true));
        var valid=AdmissionWorkspace.Sample();var changed=valid.Find("HS005")!;valid.Edit(changed with {Name="Mẫu lịch sử đã sửa"});
        byte[] bytes=Encoding.ASCII.GetBytes("%PDF-1.4\n% legacy fixture");
        await using var db=new SqlConnection(target);await db.OpenAsync();
        async Task Execute(string sql,params (string Key,object Value)[] args)
        {
            await using var cmd=db.CreateCommand();cmd.CommandText=sql;foreach(var arg in args)cmd.Parameters.AddWithValue(arg.Key,arg.Value);
            await cmd.ExecuteNonQueryAsync();
        }
        async Task<long> Count(string sql){await using var cmd=db.CreateCommand();cmd.CommandText=sql;return Convert.ToInt64(await cmd.ExecuteScalarAsync());}
        await Execute(oldSchema);
        await Execute("INSERT INTO dbo.workspace VALUES(1,7,@snapshot)",("@snapshot",invalid.SnapshotJson()));
        Reject<InvalidOperationException>(()=>store.LoadOrCreate());
        Require(await Count("SELECT schema_version FROM dbo.ts_web_marker WHERE id=1")==1 &&
            await Count("SELECT COUNT_BIG(*) FROM sys.tables WHERE name LIKE 'rel[_]%'")==0,"failed upgrade rolls back DDL and marker");
        await Execute("UPDATE dbo.workspace SET snapshot=@snapshot WHERE id=1",("@snapshot",valid.SnapshotJson()));
        await Execute("INSERT INTO dbo.documents(applicant_id,revision,kind,filename,mime,uploaded_utc,content) VALUES('HS005',1,N'Bìa học bạ','old.pdf','application/pdf',@time,@bytes)",
            ("@time",DateTimeOffset.UtcNow.ToString("O")),("@bytes",bytes));
        var upgraded=store.LoadOrCreate();
        Require(upgraded.Version==7 && upgraded.Workspace.Pending().SequenceEqual(valid.Pending()) &&
            upgraded.Workspace.ReviewHistory().Count==valid.ReviewHistory().Count &&
            store.Documents(7,"HS005").Count==1,"upgrade parity and BLOB kept");
        Require(await Count("SELECT schema_version FROM dbo.ts_web_marker WHERE id=1")==2 &&
            await Count("SELECT COUNT_BIG(*) FROM dbo.rel_versions")==36 &&
            await Count("SELECT COUNT_BIG(*) FROM dbo.rel_review_versions WHERE has_version_snapshot=0")>=1 &&
            await Count("SELECT COUNT_BIG(*) FROM dbo.rel_document_versions WHERE has_version_snapshot=0")==1,"legacy revision absence honestly flagged");
        Require(store.LoadOrCreate().Version==7,"idempotent upgrade");
        Console.WriteLine("PASS SQL Web RC6: RC5 migration rollback, v2 marker, history/document missing-revision flags, idempotent reopen");
    }

}
