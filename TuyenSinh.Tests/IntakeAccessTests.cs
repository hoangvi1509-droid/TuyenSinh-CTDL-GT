using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Web.Services;
using TuyenSinh.Core;
using System.Security.Claims;

namespace TuyenSinh.Tests;

[TestClass]
public class IntakeAccessTests
{
    private string dir=null!;
    private SqliteWorkspaceStore root=null!;
    private DemoAccounts accounts=null!;
    private IntakeDirectory directory=null!;
    private IntakeAccess access=null!;
    private ClaimsPrincipal admin=null!;
    private Intake round=null!;

    [TestInitialize] public void Create()
    {
        dir=Path.Combine(Path.GetTempPath(),"ts-permissions-"+Guid.NewGuid().ToString("N"));
        root=new(Path.Combine(dir,"test.sqlite3"));_=root.LoadOrCreate();
        accounts=new(TimeProvider.System,root);directory=new(root,accounts);access=new(root,accounts);
        admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        var now=DateTimeOffset.UtcNow;
        round=directory.Save(admin,new(-1,"Đợt phân công",now.AddDays(-1),now.AddDays(1),true,0));
    }
    [TestCleanup] public void Cleanup()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);
    }
    private OfficerGrant Grant(int id)=>access.List(admin,id).Single(x=>x.Officer=="canbo");

    [TestMethod] public void StaffMustBeAssignedAndCannotGrantOwnAccess()
    {
        var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
        Assert.IsNotNull(staff);
        Assert.IsNull(accounts.SignIn("canbo","CanBo!Demo22",round.Id));
        var initial=Grant(round.Id);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>access.Set(staff,initial,true));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>access.Recent(staff));
        access.Set(admin,initial,true);
        Assert.ThrowsException<InvalidOperationException>(()=>access.Set(admin,initial,true));
        Assert.IsNotNull(accounts.SignIn("canbo","CanBo!Demo22",round.Id));
        Assert.IsNull(accounts.SignIn("canbo2","CanBo2!Demo22",round.Id));
        Assert.IsNotNull(new DemoAccounts(TimeProvider.System,root).SignIn("canbo","CanBo!Demo22",round.Id));
    }

    [TestMethod] public void RevocationReleasesOnlyAffectedHoldAndOldSessionCannotRevive()
    {
        access.Set(admin,Grant(round.Id),true);
        var staff=accounts.SignIn("canbo","CanBo!Demo22",round.Id)!;
        var original=accounts.SignIn("canbo","CanBo!Demo22")!;
        var store=directory.For(staff);var saved=store.LoadOrCreate();
        saved.Workspace.Add(new Applicant("Q","Hồ sơ Q","Nhóm A",8,9,7,true));
        store.Save(saved.Workspace,saved.Version);
        var flow=new StaffReviewWorkflow(store,accounts);
        var ticket=flow.ClaimNext(staff);
        var defaultFlow=new StaffReviewWorkflow(root,accounts);
        var keep=defaultFlow.ClaimNext(original);
        access.Set(admin,Grant(round.Id),false);
        Assert.IsTrue(defaultFlow.Load(original,keep.Token).OwnsHold);
        Assert.IsFalse(accounts.IsActive(staff));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>flow.Renew(staff,ticket.Token));
        var reviewer=accounts.SignIn("admin","QuanTri!Demo22",round.Id)!;
        Assert.AreEqual("Q",flow.ClaimNext(reviewer).Hold.ApplicantId);
        access.Set(admin,Grant(round.Id),true);
        Assert.IsFalse(accounts.IsActive(staff));
        Assert.IsNotNull(accounts.SignIn("canbo","CanBo!Demo22",round.Id));
    }

    [TestMethod] public void AuditTracksScheduleGrantsAndSuccessfulExcelOnly()
    {
        access.Set(admin,Grant(round.Id),true);
        directory.Save(admin,round with {Enabled=false});
        var scopedAdmin=accounts.SignIn("admin","QuanTri!Demo22",round.Id)!;
        var reports=new IntakeReports(directory.For(scopedAdmin),accounts);
        var r=reports.Read(scopedAdmin);
        Assert.ThrowsException<InvalidOperationException>(()=>reports.Export(scopedAdmin,r.Version+1,r.Intake.Revision));
        reports.Export(scopedAdmin,r.Version,r.Intake.Revision);
        var events=access.Recent(admin,round.Id);
        CollectionAssert.AreEqual(new[]{"Tạo báo cáo Excel","Cập nhật đợt","Cấp quyền","Tạo đợt"},events.Select(x=>x.Action).ToArray());
        Assert.IsTrue(events.All(x=>x.Actor=="admin"));
        Assert.AreEqual(0,access.Recent(admin,0).Count);
    }
}
