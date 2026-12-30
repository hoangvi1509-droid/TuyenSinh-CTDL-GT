using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Security.Claims;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
/// <summary>Candidate sign-up and admin-created staff accounts.</summary>
[TestClass]
public class AccountTests
{
    private readonly DemoAccounts accounts=new();
    private ClaimsPrincipal Staff()=>accounts.SignIn("canbo","CanBo!Demo22")!;
    [TestMethod] public void VerifyPasswordChecksTheSignedInAccountOnly()
    {
        var staff=Staff();
        Assert.IsNotNull(staff);
        Assert.IsTrue(accounts.VerifyPassword(staff,"CanBo!Demo22"));
        Assert.IsFalse(accounts.VerifyPassword(staff,"Demo@12345"));
        Assert.IsFalse(accounts.VerifyPassword(staff,"QuanTri!Demo22"));
        Assert.IsFalse(accounts.VerifyPassword(new ClaimsPrincipal(new ClaimsIdentity()),"CanBo!Demo22"));
    }
}
