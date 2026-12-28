using System.Security.Claims;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass] public class OfficerPasswordCheckTests
{
    [TestMethod] public void OnlyTheSignedInOfficersOwnPasswordIsAccepted()
    {
        var accounts = new DemoAccounts();
        var officer = accounts.SignIn("canbo", "CanBo!Demo22")!;
        Assert.IsTrue(accounts.VerifyPassword(officer, "CanBo!Demo22"));
        foreach (var wrong in new[] { "", "Demo@12345", "CanBo2!Demo22", "canbo!demo22", new string('x', 129) })
            Assert.IsFalse(accounts.VerifyPassword(officer, wrong));
        accounts.Revoke(officer);
        Assert.IsFalse(accounts.VerifyPassword(officer, "CanBo!Demo22"));
        Assert.IsFalse(accounts.VerifyPassword(new ClaimsPrincipal(new ClaimsIdentity()), "CanBo!Demo22"));
    }
    [TestMethod] public void CandidateSessionIsNotAnOfficer()
    {
        var accounts = new DemoAccounts();
        var candidate = accounts.OpenCandidateSession(new CandidateIdentity("WEB-1", "0900000001"))!;
        Assert.IsFalse(accounts.VerifyPassword(candidate, "CanBo!Demo22"));
    }
}
