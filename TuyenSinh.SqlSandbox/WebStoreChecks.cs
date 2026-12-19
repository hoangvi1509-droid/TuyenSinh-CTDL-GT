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
        byte[] bytes=Encoding.ASCII.GetBytes("%PDF-1.4\n% SQL Web synthetic");
        long id=store.AddDocument(view.Version,a.Id,1,SqliteWorkspaceStore.Kinds[0],"mau.pdf",bytes);
        Require(reopened.Documents(view.Version,a.Id).Single().Id==id && reopened.GetDocument(view.Version,a.Id,id).Data.SequenceEqual(bytes),"BLOB identity and read");
        Reject<InvalidOperationException>(()=>reopened.GetDocument(view.Version,r2.Identity.ApplicantId,id));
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
        var reset=reopened.Save(new AdmissionWorkspace(),supplemented.Version,true);
        Require(store.ResolveCandidateAccess(receipt.AccessCode) is null && store.LoadOrCreate().Version==reset,"reset grants and store");
        Console.WriteLine("PASS SQL Web provider: reopen, receipt, draft CAS, OTP, BLOB/OCR upsert, concurrent staff, hashed lease, review, supplement, reset");
        // Separate fresh database for actual Web HTTP test. No SQLite fallback.
        Console.WriteLine("WEB_HTTP_DB="+await NewDatabase(master));
    }
}
