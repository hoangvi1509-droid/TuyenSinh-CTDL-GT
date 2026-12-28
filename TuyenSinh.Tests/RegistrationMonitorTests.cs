using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Web.Services;
using System.Security.Claims;

namespace TuyenSinh.Tests;

[TestClass]
public class RegistrationMonitorTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public void Advance(int seconds) => Now = Now.AddSeconds(seconds);
    }

    private readonly Clock clock = new();
    private RegistrationMonitor monitor = null!;
    private DemoAccounts accounts = null!;
    private ClaimsPrincipal admin = null!;

    [TestInitialize]
    public void Setup()
    {
        monitor = new(clock);
        accounts = new(clock);
        admin = accounts.SignIn("admin", "QuanTri!Demo22")!;
    }

    private RegistrationSnapshot Read() => monitor.Read(admin, accounts, 0);

    [TestMethod]
    public void FifthFailureTriggersAlertAndAgedEventsMoveBetweenBands()
    {
        monitor.Record(0, RegistrationEvent.InvitationRejected);
        monitor.Record(0, RegistrationEvent.OtpRejected);
        monitor.Record(0, RegistrationEvent.LookupRejected);
        monitor.Record(0, RegistrationEvent.LookupRejected);
        Assert.IsFalse(Read().Alert);
        monitor.Record(0, RegistrationEvent.InvitationRejected);
        clock.Advance(299);
        Assert.IsTrue(Read().Alert);
        clock.Advance(1);
        Assert.IsFalse(Read().Alert);
        Assert.AreEqual(5L, Read().Previous.Failures);
        Assert.AreEqual(5L, Read().Total.Failures);
        clock.Advance(300);
        Assert.AreEqual(5L, Read().Earlier.Failures);
        clock.Advance(299);
        Assert.AreEqual(5L, Read().Total.Failures);
        clock.Advance(1);
        Assert.AreEqual(0L, Read().Total.Failures);
        monitor.Record(0, RegistrationEvent.Activated);
        Assert.AreEqual(1L, Read().Recent.Activated);
        Assert.AreEqual(0L, Read().Total.Failures);
    }

    [TestMethod]
    public void StatisticsRejectOfficersCandidatesOtherIntakesAndRevokedSessions()
    {
        var officer = accounts.SignIn("canbo", "CanBo!Demo22")!;
        var candidate = accounts.OpenCandidateSession(new CandidateIdentity("WEB-DEMO","0900000001"))!;
        Assert.ThrowsException<UnauthorizedAccessException>(() => monitor.Read(officer, accounts, 0));
        Assert.ThrowsException<UnauthorizedAccessException>(() => monitor.Read(candidate, accounts, 0));
        Assert.ThrowsException<UnauthorizedAccessException>(() => monitor.Read(admin, accounts, 1));
        accounts.Revoke(admin);
        Assert.ThrowsException<UnauthorizedAccessException>(() => Read());
    }

    [TestMethod]
    public void OnlyPortalRateLimitsAreCountedAndTheyStayOutsideIntakes()
    {
        var context = new DefaultHttpContext();
        monitor.RejectedByLimiter(context);
        Assert.IsFalse(Read().PortalAlert);
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new CandidatePortalEndpoint()), "test"));
        monitor.RejectedByLimiter(context);
        Assert.IsTrue(Read().PortalAlert);
        Assert.AreEqual(1L, Read().Unassigned.Limited);
        Assert.AreEqual(0L, Read().Recent.Limited);
        Assert.IsFalse(Read().Alert);
        clock.Advance(300);
        Assert.IsFalse(Read().PortalAlert);
    }

    [TestMethod]
    public void FailedOtpUsesOnlyLiveServerChallengeAndFiveAttemptsStopThatChallenge()
    {
        var otp = new CandidateStartOtp(clock);
        var challenge = otp.Issue(3, "demo", "0900000001");
        for (int i = 0; i < 5; i++)
        {
            Assert.IsNull(otp.Confirm(challenge.Ticket, "invalid", out var intake));
            Assert.AreEqual<int?>(3, intake);
        }
        Assert.IsNull(otp.Confirm(challenge.Ticket, challenge.Code, out _));
        clock.Advance(180);
        Assert.IsNull(otp.Confirm(challenge.Ticket, challenge.Code, out var expired));
        Assert.IsNull(expired);
        Assert.IsNull(otp.Confirm("unknown", "invalid", out var missing));
        Assert.IsNull(missing);
        var next = otp.Issue(3, "demo", "0900000001");
        Assert.IsNotNull(otp.Confirm(next.Ticket, next.Code, out _));
    }

    [TestMethod]
    public void ConcurrentUpdatesPreserveTotalsAndIntakeIsolation()
    {
        Parallel.For(0, 1000, i =>
        {
            monitor.Record(i % 2, RegistrationEvent.Activated);
            monitor.Record(1, RegistrationEvent.LookupRejected);
            monitor.Record(0, RegistrationEvent.Reopened);
        });
        monitor.Record(null, RegistrationEvent.OtpRejected);
        Assert.AreEqual(500L, Read().Recent.Activated);
        Assert.AreEqual(1000L, Read().Recent.Reopened);
        Assert.AreEqual(0L, Read().Recent.Failures);
        Assert.AreEqual(1L, Read().Unassigned.Otp);
        var other = accounts.SignIn("admin","QuanTri!Demo22",1)!;
        Assert.AreEqual(1000L, monitor.Read(other,accounts,1).Recent.Lookup);
        Assert.IsTrue(monitor.Read(other,accounts,1).Alert);
    }
}
