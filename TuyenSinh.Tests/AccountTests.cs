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
    [TestMethod] public void VerifyPasswordChecksTheSignedInAccountOnly()
    {
        var staff=Staff();
        Assert.IsTrue(accounts.VerifyPassword(staff,"CanBo!Demo22"));
        Assert.IsFalse(accounts.VerifyPassword(staff,"Demo@12345"));
        Assert.IsFalse(accounts.VerifyPassword(staff,"QuanTri!Demo22"));
        Assert.IsFalse(accounts.VerifyPassword(new ClaimsPrincipal(new ClaimsIdentity()),"CanBo!Demo22"));
    }
}
