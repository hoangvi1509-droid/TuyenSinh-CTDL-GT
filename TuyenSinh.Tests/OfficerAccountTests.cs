using Microsoft.AspNetCore.DataProtection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OtpNet;
using TuyenSinh.Web.Services;
using System.Security.Claims;

namespace TuyenSinh.Tests;

[TestClass]
public class OfficerAccountTests
{
    private sealed class TestTime:TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private readonly TestTime clock=new();
    private readonly EphemeralDataProtectionProvider keys=new();
    private readonly string dir=Path.Combine(Path.GetTempPath(),"officer-"+Guid.NewGuid().ToString("N"));
    private SqliteWorkspaceStore store=null!;
    private DemoAccounts accounts=null!;
    private ClaimsPrincipal admin=null!;
    private const string Name="cb.linh",Pass="Sample-Only-66!";
    [TestInitialize] public void Setup()
    {
        store=new(Path.Combine(dir,"test.sqlite3"));_=store.LoadOrCreate();
        accounts=new(clock,store,keys);admin=accounts.SignIn("admin","QuanTri!Demo22")!;
    }
    [TestCleanup] public void Clear()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if(Directory.Exists(dir))Directory.Delete(dir,true);
    }
    private string Code(OfficerSetup request)=>new Totp(Base32Encoding.ToBytes(request.Secret)).ComputeTotp(clock.Now.UtcDateTime);
    private OfficerSetup Activate()
    {
        string invite=accounts.InviteOfficer(admin,Name,0);
        var setup=accounts.BeginEnrollment(Name,invite)!;
        Assert.IsTrue(accounts.FinishEnrollment(setup.Ticket,Pass,Code(setup)));
        Assert.IsNull(accounts.BeginEnrollment(Name,invite));
        Assert.IsFalse(accounts.FinishEnrollment(setup.Ticket,Pass,Code(setup)));
        return setup;
    }
    [TestMethod] public void PersonalLoginRequiresBothFactorsAndRejectsReusedCodeAfterRestart()
    {
        var user=Activate();
        Assert.IsNull(accounts.SignIn(Name,Pass,0,Code(user)));
        clock.Now=clock.Now.AddSeconds(30);
        Assert.IsNull(accounts.SignIn(Name,Pass));
        Assert.IsNull(accounts.SignIn(Name,"wrong",0,Code(user)));
        Assert.IsNotNull(accounts.SignIn(Name,Pass,0,Code(user)));
        var next=new DemoAccounts(clock,store,keys);
        Assert.IsNull(next.SignIn(Name,Pass,0,Code(user)));
        clock.Now=clock.Now.AddSeconds(30);
        Assert.IsNotNull(next.SignIn(Name,Pass,0,Code(user)));
    }
    [TestMethod] public void InvitationsArePrivateExpireAndCannotOverwriteActiveOfficers()
    {
        var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.InviteOfficer(staff,Name,0));
        Assert.ThrowsException<ArgumentException>(()=>accounts.InviteOfficer(admin,"admin",0));
        string old=accounts.InviteOfficer(admin,Name,0);
        string fresh=accounts.InviteOfficer(admin,Name,0);
        Assert.IsNull(accounts.BeginEnrollment(Name,old));
        var setup=accounts.BeginEnrollment(Name,fresh)!;
        clock.Now=clock.Now.AddMinutes(6);
        Assert.IsFalse(accounts.FinishEnrollment(setup.Ticket,Pass,Code(setup)));
        clock.Now=clock.Now.AddMinutes(10);
        Assert.IsNull(accounts.BeginEnrollment(Name,fresh));
        Activate();
        Assert.ThrowsException<InvalidOperationException>(()=>accounts.InviteOfficer(admin,Name,0));
        Assert.IsFalse(new IntakeAccess(store,accounts).Recent(admin).Any(x=>x.Detail.Contains(fresh)));
    }
    [TestMethod] public void PersonalGrantIsScopedAndEndSessionDoesNotRemoveGrant()
    {
        var user=Activate();
        var round=new IntakeDirectory(store,accounts).Save(admin,new(-1,"Đợt hai",clock.Now.AddDays(-1),clock.Now.AddDays(1),true,0));
        clock.Now=clock.Now.AddSeconds(30);
        Assert.IsNull(accounts.SignIn(Name,Pass,round.Id,Code(user)));
        var officer=accounts.SignIn(Name,Pass,0,Code(user))!;
        Assert.IsTrue(accounts.IsActive(officer));
        var session=accounts.StaffSessions(admin,0).Single();
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.EndStaffSession(officer,session));
        accounts.EndStaffSession(admin,session);
        Assert.IsFalse(accounts.IsActive(officer));
        clock.Now=clock.Now.AddSeconds(30);
        Assert.IsNotNull(accounts.SignIn(Name,Pass,0,Code(user)));
    }
    [TestMethod] public void PersonalAdminPermanentlyDisablesAllSampleCredentialsForWebLogin()
    {
        string invite=Guid.NewGuid().ToString("N");
        accounts=new(clock,store,keys,invite);
        var setup=accounts.BeginEnrollment("admin",invite)!;
        Assert.IsTrue(accounts.FinishEnrollment(setup.Ticket,Pass,Code(setup)));
        accounts=new(clock,store,keys);
        Assert.IsTrue(accounts.PersonalOnly);
        Assert.IsNull(accounts.SignIn("canbo","CanBo!Demo22"));
        Assert.IsNull(accounts.SignIn("canbo2","CanBo2!Demo22"));
        Assert.IsNull(accounts.SignIn("admin","QuanTri!Demo22"));
        clock.Now=clock.Now.AddSeconds(30);
        Assert.IsTrue(accounts.IsAdmin(accounts.SignIn("admin",Pass,0,Code(setup))!));
    }
}
