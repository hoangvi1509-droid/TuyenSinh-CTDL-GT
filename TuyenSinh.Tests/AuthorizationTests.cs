using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using System.Security.Claims;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
[TestClass]
public class AuthorizationTests
{
    private string dir="";
    private DemoAccounts accounts=null!;
    private SqliteWorkspaceStore store=null!;
    private CandidateWorkspace portal=null!;
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now {get;set;}=new(2026,1,1,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    [TestInitialize] public void Setup(){dir=Path.Combine(Path.GetTempPath(),"ts-v22-test-"+Guid.NewGuid().ToString("N"));accounts=new();store=new(Path.Combine(dir,"demo.sqlite3"));portal=new(store,accounts);}
    [TestCleanup] public void Cleanup(){SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    private ClaimsPrincipal One()=>accounts.SignIn("thisinh01","ThiSinh01!Demo")!;
    private ClaimsPrincipal Two()=>accounts.SignIn("thisinh02","ThiSinh02!Demo")!;
    private ClaimsPrincipal Staff()=>accounts.SignIn("canbo","CanBo!Demo22")!;
    private ClaimsPrincipal Admin()=>accounts.SignIn("admin","QuanTri!Demo22")!;
    private static Applicant Form(string id,string phone){var f=Exam2026.Sample();f.Identity="CC-MAU-"+id;var y=f.Years[2];return new(id,"Thí sinh giả lập", "Nhóm A",y.Marks[0]??0,y.Marks[1]??0,y.Marks[2]??0,false,Registration:new("2008-01-01",y.School,phone,RegistrationRules.NoPriority,f));}
    private static DemoPhoneVerification Otp(string id,string phone){var otp=new DemoPhoneVerification();string c=otp.Issue("Demo@12345",id,phone);Assert.IsTrue(otp.Confirm(c,id,phone));return otp;}
    private long Empty(){var saved=store.LoadOrCreate();return store.Save(new AdmissionWorkspace(),saved.Version,true);}
    [TestMethod] public void LoginRejectsWrongOrUnknownCredentials(){Assert.IsNull(accounts.SignIn("thisinh01","wrong"));Assert.IsNull(accounts.SignIn("nobody","ThiSinh01!Demo"));Assert.IsTrue(accounts.IsActive(One()));}
    [TestMethod] public void RolesAndAdministrativePermissionsAreDistinct(){var candidate=One();var staff=Staff();var admin=Admin();Assert.AreEqual("HS-TS01",accounts.RequireCandidate(candidate).ApplicantId);Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireStaff(candidate));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireCandidate(staff));accounts.RequireStaff(staff);accounts.RequireStaff(admin);Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireAdmin(staff));accounts.RequireAdmin(admin);}
    [TestMethod] public void AnonymousAndForgedPrincipalCannotPass(){var anonymous=new ClaimsPrincipal(new ClaimsIdentity());var fake=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"admin"),new Claim(ClaimTypes.Role,AdmissionRoles.Admin),new Claim(AdmissionRoles.SessionClaim,"fake")},"fake"));Assert.IsFalse(accounts.IsActive(anonymous));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireAdmin(fake));Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Load(anonymous));}
    [TestMethod] public void LogoutRevokesServerSession(){var candidate=One();var other=One();accounts.Revoke(candidate);Assert.IsFalse(accounts.IsActive(candidate));Assert.IsTrue(accounts.IsActive(other));Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Load(candidate));}
    [TestMethod] public void SessionExpiresWithoutSliding(){var clock=new Clock();var local=new DemoAccounts(clock);var user=local.SignIn("canbo","CanBo!Demo22")!;clock.Now=clock.Now.AddMinutes(29);local.RequireStaff(user);clock.Now=clock.Now.AddMinutes(1);Assert.IsFalse(local.IsActive(user));Assert.ThrowsException<UnauthorizedAccessException>(()=>local.RequireStaff(user));}
    [TestMethod] public void CandidateCannotSubmitForOtherAccountOrPhone(){long v=Empty();var user=One();Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Submit(user,v,Form("HS-TS02","0900000002"),Otp("HS-TS02","0900000002")));Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Submit(user,v,Form("HS-TS01","0900000002"),Otp("HS-TS01","0900000002")));Assert.AreEqual(0,store.LoadOrCreate().Workspace.All().Count);}
    [TestMethod] public void CandidateProjectionContainsOnlyOwnApplicantAndHistory(){long v=Empty();var one=One();var two=Two();var a=portal.Submit(one,v,Form("HS-TS01","0900000001"),Otp("HS-TS01","0900000001"));var b=portal.Submit(two,a.Version,Form("HS-TS02","0900000002"),Otp("HS-TS02","0900000002"));Assert.AreEqual("HS-TS02",b.Applicant!.Id);Assert.AreEqual(2,b.QueuePosition!.Value);Assert.IsTrue(b.Timeline.All(x=>x.Id=="HS-TS02"));var first=portal.Load(one);Assert.AreEqual("HS-TS01",first.Applicant!.Id);Assert.AreEqual(1,first.QueuePosition!.Value);Assert.IsTrue(first.Timeline.All(x=>x.Id=="HS-TS01"));}
    [TestMethod] public void CandidateRequiresOtpAndCannotEditPending(){long v=Empty();var one=One();Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(one,v,Form("HS-TS01","0900000001"),new()));var a=portal.Submit(one,v,Form("HS-TS01","0900000001"),Otp("HS-TS01","0900000001"));Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(one,a.Version,Form("HS-TS01","0900000001"),Otp("HS-TS01","0900000001")));Assert.AreEqual(1,portal.Load(one).Applicant!.Revision);}
    [TestMethod] public void CandidateCorrectionPreservesHistoryAndRejectsStaleWrite(){long v=Empty();var one=One();var two=Two();var a=portal.Submit(one,v,Form("HS-TS01","0900000001"),Otp("HS-TS01","0900000001"));var b=portal.Submit(two,a.Version,Form("HS-TS02","0900000002"),Otp("HS-TS02","0900000002"));var saved=store.LoadOrCreate();saved.Workspace.ReviewNext(new ReviewDocuments(null,null),"Thiếu học bạ");long next=store.Save(saved.Workspace,saved.Version);Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(one,b.Version,"Bổ sung mẫu"));var updated=portal.Submit(one,next,Form("HS-TS01","0900000001"),Otp("HS-TS01","0900000001"));Assert.AreEqual(2,updated.Applicant!.Revision);Assert.AreEqual(1,updated.Rounds.Count);CollectionAssert.AreEqual(new[]{"HS-TS02","HS-TS01"},store.LoadOrCreate().Workspace.Pending());}
    [TestMethod] public void CandidateDocumentAuthorizationDeniesCrossAccountAndOcr(){var one=One();var two=Two();accounts.RequireDocument(one,"HS-TS01");Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireDocument(one,"HS-TS02"));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireDocument(two,"HS-TS01"));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireDocument(one,"HS-TS01",staffOnly:true));accounts.RequireDocument(Staff(),"HS-TS01",staffOnly:true);accounts.RequireDocument(Admin(),"HS-TS02");}
    [TestMethod] public void CandidateCannotSupplementOtherApplicantOrBypassPending(){long v=Empty();var one=One();var two=Two();var a=portal.Submit(one,v,Form("HS-TS01","0900000001"),Otp("HS-TS01","0900000001"));Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(two,a.Version,"Bổ sung mẫu"));Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(one,a.Version,"Bổ sung mẫu"));Assert.AreEqual(FileStatus.Pending,portal.Load(one).Applicant!.Status);}
}
