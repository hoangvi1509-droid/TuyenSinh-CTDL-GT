using SkiaSharp;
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

    internal static async Task RunAsync(string master,SqliteFixture fixture,SourceBundle source)
    {
        var name=await NewDatabase(master);var target=Target(master,name);
        Reject<InvalidOperationException>(()=>SqliteWorkspaceStore.ForSqlServer(master));
        var store=SqliteWorkspaceStore.ForSqlServer(target);
        Require(store.Provider=="SqlServer","provider");
        var old=store.LoadOrCreate();Require(old.Workspace.All().Count==36,"sample");
        var empty=store.Save(new AdmissionWorkspace(),old.Version,true);
        var reopened=SqliteWorkspaceStore.ForSqlServer(target);
        Require(reopened.LoadOrCreate().Version==empty && reopened.LoadOrCreate().Workspace.All().Count==0,"reopen persisted snapshot");
        var roster=store.IssueCandidateInvites([new("CC-MAU-SQL-V92","0900000001")],"admin")[0];
        Reject<InvalidOperationException>(()=>store.ValidateCandidateInvitation(roster.Code,"0900000002"));
        var digest=store.ValidateCandidateInvitation(roster.Code,roster.Phone);
        var allowed=store.RedeemCandidateInvitation(digest,roster.Phone);
        Require(reopened.ApprovedIdentity(allowed.Identity)==roster.IdentityCode,"V9.2 approved identity persisted");
        Reject<InvalidOperationException>(()=>reopened.RedeemCandidateInvitation(digest,roster.Phone));
        Require(reopened.CandidateRoster().Single().Activated,"V9.2 consumed exactly once");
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
        var key63=Guid.NewGuid();
        var view=portal.Submit(ca,empty,a,otp,d2.Tag,key63);
        var replay63=newPortal.Submit(ca,empty,a,new DemoPhoneVerification(),d2.Tag,key63);
        Require(view.Receipt is not null && view.Receipt==replay63.Receipt && view.Version==replay63.Version,"V6.3 replay same receipt after lost response");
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
            var page2=await ocr.ReadStoredAsync(reopened.GetDocument(view.Version,a.Id,id),2,CancellationToken.None);
            Require(page2.Text.Contains("MATHEMATICS",StringComparison.OrdinalIgnoreCase) &&
                page2.Text.Contains("8.5",StringComparison.Ordinal) && page2.Tsv.Length>0,"OCR page 2 grade fixture");
            store.SaveOcr(view.Version,a.Id,id,2,page2);
            Require(reopened.GetOcr(view.Version,a.Id,id,2)?.Text==page2.Text,"OCR page 2 persisted");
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
            cmd.CommandText="SELECT session_id,token FROM dbo.review_assignments";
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
            // Recreate the pre-combination storage layout only in the disposable database.
            var legacy=revised with {Revision=2};
            var legacyJson=SqliteWorkspaceStore.LegacyDeclaration(legacy);
            var snapshot=System.Text.Json.Nodes.JsonNode.Parse(store.LoadOrCreate().Workspace.SnapshotJson())!;
            snapshot["Applicants"]![0]=System.Text.Json.Nodes.JsonNode.Parse(legacyJson);
            await using(var cmd=db.CreateCommand())
            {
                cmd.CommandText="""
                    UPDATE dbo.workspace SET snapshot=@json WHERE id=1;
                    UPDATE dbo.rel_versions SET sample_group=@g,score1=@s1,score2=@s2,score3=@s3,
                        has_ranking_scores=1,declaration=@d WHERE code=@id AND revision=2;
                    """;
                cmd.Parameters.AddWithValue("@json",snapshot.ToJsonString());
                cmd.Parameters.AddWithValue("@id",legacy.Id);
                cmd.Parameters.AddWithValue("@g",legacy.Group);
                cmd.Parameters.AddWithValue("@s1",legacy.Score1);
                cmd.Parameters.AddWithValue("@s2",legacy.Score2);
                cmd.Parameters.AddWithValue("@s3",legacy.Score3);
                cmd.Parameters.AddWithValue("@d",legacyJson);
                await cmd.ExecuteNonQueryAsync();
            }
            var upgraded=store.LoadOrCreate();
            Require(upgraded.Workspace.Find(a.Id) is {Group:"A00",Revision:2,Score1:8.2m} &&
                reopened.LoadOrCreate().Workspace.CheckInvariant(),"upgrade legacy SQL ranking and reopen");
            Console.WriteLine("Legacy SQL ranking upgrade: PASS");
        }
        var secondForm=Exam2026.Sample();secondForm.Identity="CC-MAU-SQL-DOC2";
        var otherApplicant=a with { Id=r2.Identity.ApplicantId,Name="Người khác mẫu",
            Registration=new("2007-03-02",y.School,r2.Identity.Phone,RegistrationRules.NoPriority,secondForm) };
        var otp3=new DemoPhoneVerification();
        Require(otp3.Confirm(otp3.Issue("Demo@12345",otherApplicant.Id,r2.Identity.Phone),otherApplicant.Id,r2.Identity.Phone),"second OTP");
        var submitted=portal.Submit(cb,corrected.Version,otherApplicant,otp3);
        store.AddDocument(submitted.Version,otherApplicant.Id,1,SqliteWorkspaceStore.Kinds[7],"renamed.pdf",bytes);
        var held=one.ClaimNext(staff);
        var audit=new DuplicateReviews(store,accounts);
        Require(audit.Read(staff,held.Token).Count==0,"ignore previous document revision");
        var cover=PracticeProfiles.Pictures(PracticeCase.MinhAnh).First().Bytes;
        using(var sourceImage=SKBitmap.Decode(cover))
        using(var image=sourceImage.Resize(new SKSizeI(sourceImage.Width/2,sourceImage.Height/2),new SKSamplingOptions(SKFilterMode.Linear)))
        using(var frame=SKImage.FromBitmap(image))
        using(var jpeg=frame.Encode(SKEncodedImageFormat.Jpeg,75))
        {
            store.AddDocument(submitted.Version,a.Id,2,SqliteWorkspaceStore.Kinds[0],"cover.png",cover);
            store.AddDocument(submitted.Version,otherApplicant.Id,1,SqliteWorkspaceStore.Kinds[7],"resized.jpg",jpeg.ToArray());
            var near=audit.Read(staff,held.Token).Single();
            Require(near.Signal==Similarity.SimilarImage && near.Shared?.Visual?.RightWidth==image.Width,"resized JPEG detected");
            Console.WriteLine("V10.6: SQL Server current PNG and half-size JPEG, different labels: PASS");
        }
        store.AddDocument(submitted.Version,a.Id,2,SqliteWorkspaceStore.Kinds[0],"fresh.pdf",bytes);
        var shared=audit.Read(staff,held.Token).Single();
        Require(shared.Signal==Similarity.SharedDocument && shared.Shared?.RightKind=="IELTS","same bytes across two accounts");
        audit.Decide(staff,held.Token,shared,DuplicateDecision.Check);
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        Require(audit.Read(admin,null).Single().Shared is not null,"document referral");
        one.Release(staff,held.Token);
        Console.WriteLine("V10.2: SQL Server shared document, renamed file, revision and referral: PASS");
        var reset=reopened.Save(new AdmissionWorkspace(),submitted.Version,true);
        Require(store.ResolveCandidateAccess(receipt.AccessCode) is null && store.LoadOrCreate().Version==reset,"reset grants and store");
        Console.WriteLine("PASS SQL Web relational provider: reopen, receipt, draft CAS, OTP, BLOB/OCR upsert, concurrent staff, hashed lease, review, supplement, reset");
        await VerifyRc5Upgrade(master);
        await VerifyWebFixtureMigration(master,fixture,source);
        await BenchmarkAsync(master);
        await ParallelAdmissionChecks.RunAsync(Target(master,await NewDatabase(master)));
        // Separate fresh database for actual Web HTTP test. No SQLite fallback.
        Console.WriteLine("WEB_HTTP_DB="+await NewDatabase(master));
    }
    // Tiny deterministic valid PDF, no real applicant data or external asset.
    private static byte[] OcrFixturePdf()
    {
        string stream="BT /F1 36 Tf 60 670 Td (DEMO TRANSCRIPT 2026) Tj ET";
        string second="BT /F1 32 Tf 60 670 Td (SAMPLE GRADE SHEET) Tj 0 -70 Td (MATHEMATICS 8.5) Tj 0 -60 Td (PHYSICS 9.0) Tj ET";
        string[] objects=[
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 6 0 R >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 7 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {stream.Length} >>\nstream\n{stream}\nendstream",
            $"<< /Length {second.Length} >>\nstream\n{second}\nendstream"];
        var pdf=new StringBuilder("%PDF-1.4\n");var offsets=new List<int>();
        for(int i=0;i<objects.Length;i++)
        {offsets.Add(pdf.Length);pdf.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n");}
        int xref=pdf.Length;pdf.Append($"xref\n0 {objects.Length+1}\n0000000000 65535 f \n");
        foreach(int offset in offsets)pdf.Append(offset.ToString("D10",System.Globalization.CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Length+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
    private static async Task VerifyWebFixtureMigration(string master,SqliteFixture fixture,SourceBundle source)
    {
        var target=Target(master,await NewDatabase(master));var store=SqliteWorkspaceStore.ForSqlServer(target);
        using(var db=fixture.OpenReadOnlyForWebVerification())
            Reject<SqliteWorkspaceStore.ImportFixtureFailure>(()=>store.ImportGeneratedFixture(db,true));
        await using(var check=new SqlConnection(target))
        {
            await check.OpenAsync();await using var cmd=check.CreateCommand();
            cmd.CommandText="SELECT COUNT_BIG(*) FROM sys.tables WHERE is_ms_shipped=0";
            Require((long)(await cmd.ExecuteScalarAsync())! ==0,"all Web import DDL/data rolled back");
        }
        using(var db=fixture.OpenReadOnlyForWebVerification())store.ImportGeneratedFixture(db);
        fixture.AssertUnchanged();
        var fresh=SqliteWorkspaceStore.ForSqlServer(target);var saved=fresh.LoadOrCreate();
        Require(saved.Version==source.Version && saved.Workspace.Pending().SequenceEqual(source.Workspace.Pending()) &&
            saved.Workspace.All().Count==source.Workspace.All().Count && saved.Workspace.ReviewHistory().Count==source.Workspace.ReviewHistory().Count,
            "Web migration Core parity");
        var receipt=fixture.SubmittedReceipt;var draftReceipt=fixture.DraftReceipt;
        Require(fresh.ResolveCandidateAccess(receipt.AccessCode)==receipt.Identity &&
            fresh.ResolveCandidateAccess(draftReceipt.AccessCode)==draftReceipt.Identity,"receipt hashes preserved, no plaintext migration");
        var accounts=new DemoAccounts();var portal=new CandidateWorkspace(fresh,accounts);
        var user=accounts.OpenCandidateSession(receipt.Identity)!;var draftUser=accounts.OpenCandidateSession(draftReceipt.Identity)!;
        Require(portal.Load(user).Applicant?.Id==receipt.Identity.ApplicantId && portal.Load(draftUser).Applicant is null &&
            portal.LoadDraft(draftUser)?.Data.Step==3,"reopen submitted/draft via candidate service");
        foreach(var doc in source.Documents)
        {
            var actual=fresh.GetDocument(saved.Version,doc.Code,doc.Id);
            Require(actual.Data.AsSpan().SequenceEqual(doc.Content) && actual.Info.Revision==doc.Revision,"BLOB identity bytes and revision");
        }
        foreach(var ocr in source.Ocr)
        {
            var doc=source.Documents.Single(d=>d.Id==ocr.DocumentId);
            var actual=fresh.GetOcr(saved.Version,doc.Code,doc.Id,ocr.Page);
            Require(actual?.Text==ocr.Text && actual.Tsv==ocr.Tsv,"OCR parity");
        }
        var staff=accounts.SignIn("canbo","CanBo!Demo22")!;var workflow=new StaffReviewWorkflow(fresh,accounts);
        var staffView=workflow.Load(staff);
        Require(staffView.Hold is null && staffView.Activity.Count==source.Activity.Count,"old activity, no live lease imported");
        using(var db=fixture.OpenReadOnlyForWebVerification())
            Reject<InvalidOperationException>(()=>store.ImportGeneratedFixture(db)); // never overwrite target.
        var existing=source.Documents.Single(d=>d.Code==receipt.Identity.ApplicantId);
        long next=fresh.AddDocument(saved.Version,existing.Code,existing.Revision,existing.Kind,"copied-fixture.pdf",existing.Content);
        Require(next>source.Documents.Max(d=>d.Id),"identity sequence advances after import");
        fixture.AssertUnchanged();
        if(Environment.GetEnvironmentVariable("TUYENSINH_BACKUP_ENGINE_TEST")=="1")
            await VerifyBackupRestore(master,target,saved.Version,receipt,existing,next);
        Console.WriteLine($"PASS Web SQLite->SQL migration: {saved.Workspace.All().Count} applications, {saved.Workspace.Pending().Length} FIFO, {source.Access.Count} grants, {source.Drafts.Count} draft, {source.Documents.Count} documents, {source.Ocr.Count} OCR, {source.Activity.Count} staff activity; rollback, no overwrite, receipts and source SHA unchanged");
    }

    // Exercise the same command implementation as the Visual Studio user, on a disposable database.
    private static async Task VerifyBackupRestore(string master,string sourceConnection,long version,CandidateReceipt receipt,DocumentSource doc,long uploadedId)
    {
        string folder=Path.Combine(Path.GetTempPath(),"ts-schedule-"+Guid.NewGuid().ToString("N"));
        string restored;
        try
        {
            var schedule=new BackupSchedule(sourceConnection,folder);
            var initial=await schedule.RunDue(24);
            var restarted=new BackupSchedule(sourceConnection,folder);
            var next=await restarted.RunDue(24);
            Require(initial.Created && !next.Created && initial.Item==next.Item,"backup scheduled exactly once");
            restored=await restarted.RestoreLatest();
            Console.WriteLine("V8.2: verified scheduled backup, persistent restart, skip duplicate, restore latest to separate database: PASS");
        }
        finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
        Require(restored!=new SqlConnectionStringBuilder(sourceConnection).InitialCatalog,"restore isolation");
        Console.WriteLine("V6.7: backup ID, VERIFYONLY, FILELISTONLY, restore to isolated database, DBCC CHECKDB: PASS");
        var restoredStore=SqliteWorkspaceStore.ForSqlServer(Target(master,restored));
        var originalStore=SqliteWorkspaceStore.ForSqlServer(sourceConnection);
        var before=originalStore.LoadOrCreate();var after=restoredStore.LoadOrCreate();
        Require(after.Version==version && after.Workspace.Pending().SequenceEqual(before.Workspace.Pending()) &&
            after.Workspace.SnapshotJson()==before.Workspace.SnapshotJson() &&
            restoredStore.ResolveCandidateAccess(receipt.AccessCode)==receipt.Identity &&
            restoredStore.GetDocument(version,doc.Code,uploadedId).Data.AsSpan().SequenceEqual(doc.Content),
            "backup restore independent database parity");
        Console.WriteLine("PASS SQL BACKUP CHECKSUM + VERIFYONLY + RESTORE to new demo DB; snapshot, receipt and BLOB verified");
    }
    private static async Task BenchmarkAsync(string master)
    {
        var store=SqliteWorkspaceStore.ForSqlServer(Target(master,await NewDatabase(master)));
        long version=store.LoadOrCreate().Version;
        int[] sizes=Environment.GetEnvironmentVariable("TUYENSINH_SCALE_TEST")=="1"?[100,500,1000,10000,50000,100000]:[100,500,1000];
        foreach(int size in sizes)
        {
            var ws=size>=10000?ScaleTrial.Create(size):new AdmissionWorkspace();
            if(size<10000)
            {
                for(int i=1;i<=size;i++)
                    ws.Add(new Applicant($"LOAD-{i:D5}",$"Mau thi sinh {i:D5}","Nhóm A",6+i%5,7,8,true));
                for(int i=0;i<40;i++)ws.ReviewNext();
            }
            var clock=System.Diagnostics.Stopwatch.StartNew();
            version=store.Save(ws,version,true);long writeMs=clock.ElapsedMilliseconds;
            clock.Restart();var loaded=store.LoadOrCreate();long readMs=clock.ElapsedMilliseconds;
            Require(loaded.Version==version && loaded.Workspace.All().Count==size &&
                loaded.Workspace.Pending().SequenceEqual(ws.Pending()) && loaded.Workspace.CheckInvariant(),"benchmark FIFO/invariant");
            string key=size>=10000?ScaleTrial.Code(size):$"LOAD-{size:D5}";
            Require(loaded.Workspace.FindBinary(key)?.Id==key && ws.Find(key)?.Id==key &&
                loaded.Workspace.ReviewHistory().Count==40 && loaded.Workspace.Logs().Count==size+40 &&
                loaded.Workspace.Rank("Nhóm A",10).Select(r=>r.Applicant.Id).SequenceEqual(ws.Rank("Nhóm A",10).Select(r=>r.Applicant.Id)),
                "benchmark CTDL search/rank parity");
            if(size>=10000)Console.WriteLine($"V7.9: SQL Server n={size} write_ms={writeMs} read_ms={readMs} pending={loaded.Workspace.Pending().Length} FIFO + audit + rank + search PASS");
            Console.WriteLine($"BENCH Web SQL n={size} write_ms={writeMs} read_ms={readMs} pending={loaded.Workspace.Pending().Length}; PASS");
        }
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
