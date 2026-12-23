using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using System.Security.Claims;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
/// <summary>Candidate sign-up and admin-created staff accounts.</summary>
[TestClass]
public class AccountTests
{
    private string dir="";
    private SqliteWorkspaceStore store=null!;
    private DemoAccounts accounts=null!;
    [TestInitialize] public void Setup(){dir=Path.Combine(Path.GetTempPath(),"ts-accounts-test-"+Guid.NewGuid().ToString("N"));store=new(Path.Combine(dir,"demo.sqlite3"));accounts=new(TimeProvider.System,store);}
    [TestCleanup] public void Cleanup(){SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    private ClaimsPrincipal Admin()=>accounts.SignIn("admin","QuanTri!Demo22")!;
    private ClaimsPrincipal Staff()=>accounts.SignIn("canbo","CanBo!Demo22")!;

    [TestMethod] public void SignUpCreatesCandidateWithOwnApplicantIdAndCanSignIn()
    {
        var a=accounts.RegisterCandidate("  NguyenVan.A ","Nguyễn Văn A","matkhau123","matkhau123");
        var b=accounts.RegisterCandidate("tran_b","Trần B","abc12345xyz","abc12345xyz");
        Assert.AreEqual("HS-TS003",a.ApplicantId);Assert.AreEqual("HS-TS004",b.ApplicantId);Assert.AreEqual(DemoAccounts.SignUpPhone,a.Phone);
        Assert.IsTrue(AdmissionRoles.IsReservedId(a.ApplicantId));
        var user=accounts.SignIn("nguyenvan.a","matkhau123");Assert.IsNotNull(user);
        Assert.AreEqual("HS-TS003",accounts.RequireCandidate(user!).ApplicantId);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireStaff(user!));
        Assert.IsNull(accounts.SignIn("nguyenvan.a","sai-mat-khau1"));
    }
    [TestMethod] public void VerifyPasswordChecksTheSignedInAccountOnly()
    {
        var staff=Staff();
        Assert.IsTrue(accounts.VerifyPassword(staff,"CanBo!Demo22"));
        Assert.IsFalse(accounts.VerifyPassword(staff,"Demo@12345"));
        Assert.IsFalse(accounts.VerifyPassword(staff,"QuanTri!Demo22"));
        Assert.IsFalse(accounts.VerifyPassword(new ClaimsPrincipal(new ClaimsIdentity()),"CanBo!Demo22"));
    }
    [TestMethod] public void SignUpRejectsTakenNamesAndWeakInput()
    {
        Assert.ThrowsException<InvalidOperationException>(()=>accounts.RegisterCandidate("admin","Ai đó","matkhau123","matkhau123"));
        Assert.ThrowsException<InvalidOperationException>(()=>accounts.RegisterCandidate("THISINH01","Ai đó","matkhau123","matkhau123"));
        Assert.ThrowsException<ArgumentException>(()=>accounts.RegisterCandidate("ab","Ai đó","matkhau123","matkhau123"));
        Assert.ThrowsException<ArgumentException>(()=>accounts.RegisterCandidate("tên có dấu","Ai đó","matkhau123","matkhau123"));
        Assert.ThrowsException<ArgumentException>(()=>accounts.RegisterCandidate("hocsinh","Ai đó","ngan1","ngan1"));
        Assert.ThrowsException<ArgumentException>(()=>accounts.RegisterCandidate("hocsinh","Ai đó","chicochu","chicochu"));
        Assert.ThrowsException<ArgumentException>(()=>accounts.RegisterCandidate("hocsinh","Ai đó","hocsinh123","hocsinh123"));
        Assert.ThrowsException<ArgumentException>(()=>accounts.RegisterCandidate("hocsinh","Ai đó","matkhau123","matkhau124"));
        Assert.ThrowsException<ArgumentException>(()=>accounts.RegisterCandidate("hocsinh","<b>x</b>","matkhau123","matkhau123"));
        accounts.RegisterCandidate("hocsinh","Học sinh","matkhau123","matkhau123");
        Assert.ThrowsException<InvalidOperationException>(()=>accounts.RegisterCandidate("HocSinh","Người khác","matkhau456","matkhau456"));
    }
    [TestMethod] public void SignedUpAndStaffAccountsSurviveRestartAsHashesOnly()
    {
        var id=accounts.RegisterCandidate("hocsinh","Học sinh","matkhau123","matkhau123");
        accounts.CreateStaff(Admin(),"canbo.moi","Cán bộ mới","CanBo2026x");
        var stored=store.LoadAccounts();Assert.AreEqual(2,stored.Count);
        foreach(var a in stored){Assert.AreEqual(16,a.Salt.Length);Assert.AreEqual(32,a.Hash.Length);}
        var restarted=new DemoAccounts(TimeProvider.System,store);
        Assert.AreEqual(id.ApplicantId,restarted.RequireCandidate(restarted.SignIn("hocsinh","matkhau123")!).ApplicantId);
        restarted.RequireStaff(restarted.SignIn("canbo.moi","CanBo2026x")!);
        Assert.AreEqual("HS-TS004",restarted.RegisterCandidate("hocsinh2","Học sinh 2","matkhau123","matkhau123").ApplicantId);
    }
    [TestMethod] public void OnlyAdminCreatesStaffAndStaffCannotSignUpThemselvesAsStaff()
    {
        var candidateUser=accounts.SignIn("thisinh01","ThiSinh01!Demo")!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.CreateStaff(Staff(),"canbo2","Cán bộ 2","TuyenSinh26x"));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.CreateStaff(candidateUser,"canbo2","Cán bộ 2","TuyenSinh26x"));
        accounts.CreateStaff(Admin(),"canbo2","Cán bộ 2","TuyenSinh26x");
        var staff=accounts.SignIn("canbo2","TuyenSinh26x")!;
        accounts.RequireStaff(staff);Assert.IsFalse(accounts.IsAdmin(staff));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireCandidate(staff));
        accounts.RegisterCandidate("hs01","Học sinh","matkhau123","matkhau123");
        var signedUp=accounts.SignIn("hs01","matkhau123")!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireStaff(signedUp));
    }
    [TestMethod] public void LockSignsOutAtOnceAndBlocksSignInButNotBuiltIns()
    {
        var admin=Admin();
        accounts.RegisterCandidate("hocsinh","Học sinh","matkhau123","matkhau123");
        var user=accounts.SignIn("hocsinh","matkhau123")!;Assert.IsTrue(accounts.IsActive(user));
        accounts.SetActive(admin,"hocsinh",false);
        Assert.IsFalse(accounts.IsActive(user));Assert.IsNull(accounts.SignIn("hocsinh","matkhau123"));
        Assert.IsFalse(new DemoAccounts(TimeProvider.System,store).SignIn("hocsinh","matkhau123") is not null);
        accounts.SetActive(admin,"hocsinh",true);Assert.IsNotNull(accounts.SignIn("hocsinh","matkhau123"));
        Assert.ThrowsException<InvalidOperationException>(()=>accounts.SetActive(admin,"canbo",false));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.SetActive(Staff(),"hocsinh",false));
        var list=accounts.List(admin);Assert.AreEqual(5,list.Count);Assert.IsTrue(list[^1].Active);Assert.AreEqual("HS-TS003",list[^1].ApplicantId);
    }
    [TestMethod] public void SignedUpCandidateSubmitsOwnFormAndStaffCannotTakeTheId()
    {
        var id=accounts.RegisterCandidate("hocsinh","Học sinh","matkhau123","matkhau123");
        var user=accounts.SignIn("hocsinh","matkhau123")!;var portal=new CandidateWorkspace(store,accounts);
        var saved=store.LoadOrCreate();long v=store.Save(new AdmissionWorkspace(),saved.Version,true);
        var f=Exam2026.Sample();f.Identity="CC-MAU-"+id.ApplicantId;var y=f.Years[2];
        var form=new Applicant(id.ApplicantId,"Học sinh","Nhóm A",y.Marks[0]??0,y.Marks[1]??0,y.Marks[2]??0,false,Registration:new("2008-01-01",y.School,id.Phone,RegistrationRules.NoPriority,f));
        var otp=new DemoPhoneVerification();string code=otp.Issue("Demo@12345",id.ApplicantId,id.Phone);Assert.IsTrue(otp.Confirm(code,id.ApplicantId,id.Phone));
        var view=portal.Submit(user,v,form,otp);
        Assert.AreEqual(FileStatus.Pending,view.Applicant!.Status);Assert.AreEqual(1,view.QueuePosition);
        Assert.IsTrue(AdmissionRoles.IsReservedId("hs-ts123"));Assert.IsFalse(AdmissionRoles.IsReservedId("HS037"));
    }
    [TestMethod] public void NewApplicantIdSkipsRecordsAlreadyInWorkspace()
    {
        var saved=store.LoadOrCreate();var ws=saved.Workspace;
        ws.Add(new Applicant("HS-TS003","Hồ sơ cũ","Nhóm A",8,8,8,true));store.Save(ws,saved.Version);
        Assert.AreEqual("HS-TS004",accounts.RegisterCandidate("hocsinh","Học sinh","matkhau123","matkhau123").ApplicantId);
    }
    [TestMethod] public void GeneratedPasswordsAreValid()
    {
        for(int i=0;i<50;i++){string p=DemoAccounts.GeneratePassword();Assert.AreEqual(12,p.Length);DemoAccounts.ValidateNewAccount("canbo.moi","Cán bộ",p,p);}
    }
}
