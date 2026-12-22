using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class IntakeTests
{
    private static Intake Open()
    {
        var now=DateTimeOffset.UtcNow;
        return new(-1,"Đợt thử",now.AddHours(-1),now.AddHours(1),true,0);
    }

    [TestMethod]
    public void OpeningInclusiveAndClosingExclusiveInVietnam()
    {
        var r=Open();
        Assert.IsFalse(r.Accepts(r.Opens.AddSeconds(-1)));
        Assert.IsTrue(r.Accepts(r.Opens));
        Assert.IsTrue(r.Accepts(r.Closes.AddSeconds(-1)));
        Assert.IsFalse(r.Accepts(r.Closes));
        Assert.IsFalse((r with {Enabled=false}).Accepts(r.Opens));
        StringAssert.Contains(r.Schedule,"giờ Việt Nam");
    }

    [TestMethod]
    public void DirectoryGuardsSessionsReceiptsAndConcurrentChanges()
    {
        WithStore((root,d,accounts)=>{
            var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
            var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
            Assert.ThrowsException<UnauthorizedAccessException>(()=>d.Save(staff,Open()));
            Assert.ThrowsException<InvalidOperationException>(()=>d.Resolve("1;"));
            var r=d.Save(admin,Open());
            Assert.ThrowsException<InvalidOperationException>(()=>d.Save(admin,Open()));
            var store=d.Resolve(r.Id.ToString());
            Assert.AreEqual(0,store.LoadOrCreate().Workspace.All().Count);
            var ticket=store.CreateCandidateAccess("0900000002");
            var candidate=accounts.OpenCandidateSession(ticket.Identity,r.Id)!;
            Assert.AreEqual(r.Id,d.For(candidate).IntakeId);
            Assert.IsNull(root.ResolveCandidateAccess(ticket.AccessCode));
            Assert.ThrowsException<UnauthorizedAccessException>(()=>new CandidateWorkspace(root,accounts).Load(candidate));
            Assert.ThrowsException<UnauthorizedAccessException>(()=>new StaffReviewWorkflow(store,accounts).Load(staff));
            d.Save(admin,r with {Enabled=false});
            Assert.ThrowsException<InvalidOperationException>(()=>d.Save(admin,r));
            Assert.ThrowsException<IntakeClosedException>(()=>store.CreateCandidateAccess("0900000001"));
            Assert.AreEqual(ticket.Identity,store.ResolveCandidateAccess(ticket.AccessCode));
            Assert.AreEqual(2,d.All().Count);
        });
    }

    [TestMethod]
    public void ClosingBlocksNewSubmissionFromPreviouslyLoadedWorkspace()
    {
        WithStore((root,d,accounts)=>{
            var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
            var r=d.Save(admin,Open());
            var store=d.Resolve(r.Id.ToString());
            var pending=store.LoadOrCreate();
            pending.Workspace.Add(new Applicant("INT-01","Nguyễn Thị Mẫu","Nhóm A",8,8,9,false));
            var closed=d.Save(admin,r with {Enabled=false});
            Assert.ThrowsException<IntakeClosedException>(()=>store.Save(pending.Workspace,pending.Version));
            Assert.AreEqual(0,store.LoadOrCreate().Workspace.All().Count);
            d.Save(admin,closed with {Enabled=true});
            store.Save(pending.Workspace,pending.Version);
            Assert.IsNotNull(store.LoadOrCreate().Workspace.Find("INT-01"));
            Assert.IsNull(root.LoadOrCreate().Workspace.Find("INT-01"));
        });
    }
    private static void WithStore(Action<SqliteWorkspaceStore,IntakeDirectory,DemoAccounts> test)
    {
        string folder=Path.Combine(Path.GetTempPath(),"ts-intake-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(folder,"test.sqlite3"));
            _=store.LoadOrCreate();
            var accounts=new DemoAccounts();
            test(store,new(store,accounts),accounts);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
