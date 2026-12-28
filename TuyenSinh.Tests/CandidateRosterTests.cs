using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using TuyenSinh.Web.Services;
using TuyenSinh.Core;

namespace TuyenSinh.Tests;

[TestClass]
public class CandidateRosterTests
{
    private string dir="";
    private SqliteWorkspaceStore store=null!;
    private Clock clock=null!;
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now {get;set;}=new(2026,1,1,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    [TestInitialize] public void Setup()
    {
        dir=Path.Combine(Path.GetTempPath(),"ts-roster-"+Guid.NewGuid().ToString("N"));
        clock=new();store=new(Path.Combine(dir,"demo.sqlite3"),clock);
        store.LoadOrCreate();
    }
    [TestCleanup] public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        if(Directory.Exists(dir))Directory.Delete(dir,true);
    }
    private CandidateInvitation Issue(string identity="CC-MAU-TEST",bool replace=false)=>
        store.IssueCandidateInvites([new(identity,"0900000001")],"admin",replace)[0];

    [TestMethod] public void UnknownCodeWrongPhoneAndReuseRejected()
    {
        var invite=Issue();
        Assert.ThrowsException<InvalidOperationException>(()=>store.ValidateCandidateInvitation(new string('0',32),invite.Phone));
        Assert.ThrowsException<InvalidOperationException>(()=>store.ValidateCandidateInvitation(invite.Code,"0900000002"));
        string digest=store.ValidateCandidateInvitation(invite.Code,invite.Phone);
        var receipt=store.RedeemCandidateInvitation(digest,invite.Phone);
        Assert.AreEqual(invite.IdentityCode,store.ApprovedIdentity(receipt.Identity));
        Assert.IsTrue(store.CandidateRoster().Single().Activated);
        Assert.ThrowsException<InvalidOperationException>(()=>store.RedeemCandidateInvitation(digest,invite.Phone));
        Assert.ThrowsException<InvalidOperationException>(()=>Issue(replace:true));
        Assert.AreEqual(receipt.Identity,store.ResolveCandidateAccess(receipt.AccessCode));
    }
    [TestMethod] public void DraftCannotReplaceApprovedIdentityAndFailedChangeKeepsOriginal()
    {
        var invite=Issue();
        var digest=store.ValidateCandidateInvitation(invite.Code,invite.Phone);
        var own=store.RedeemCandidateInvitation(digest,invite.Phone).Identity;
        var exam=Exam2026.Sample();
        exam.Identity=invite.IdentityCode;
        var draft=new CandidateDraft("Thí sinh mẫu","2008-01-01","Nhóm A",RegistrationRules.NoPriority,exam,1);
        var saved=store.SaveDraft(own,0,draft,null);
        exam.Identity="CC-MAU-OTHER";
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.SaveDraft(own,0,draft,saved.Tag));
        var original=store.LoadDraft(own)!;
        Assert.AreEqual(saved.Tag,original.Tag);
        Assert.AreEqual(invite.IdentityCode,original.Data.Exam.Identity);
    }

    [TestMethod] public void ReissuingWhileOtpIsOpenCannotGrantASecondReceipt()
    {
        var invite=Issue();
        var digest=store.ValidateCandidateInvitation(invite.Code,invite.Phone);
        var otp=new CandidateStartOtp(clock);
        var challenge=otp.Issue(0,digest,invite.Phone);
        var replacement=Issue(replace:true);
        var verified=otp.Confirm(challenge.Ticket,challenge.Code)!;
        Assert.IsNull(store.TryRedeemCandidateInvitation(verified.Digest,verified.Phone));
        Assert.IsFalse(store.CandidateRoster().Single().Activated);
        var next=store.ValidateCandidateInvitation(replacement.Code,replacement.Phone);
        Assert.IsNotNull(store.TryRedeemCandidateInvitation(next,replacement.Phone));
        Assert.IsNull(store.TryRedeemCandidateInvitation(next,replacement.Phone));
    }

    [TestMethod] public void ReplacementInvalidatesOldAndExpiryIsEnforced()
    {
        var first=Issue();
        Assert.ThrowsException<InvalidOperationException>(()=>Issue());
        var second=Issue(replace:true);
        Assert.AreNotEqual(first.Code,second.Code);
        Assert.ThrowsException<InvalidOperationException>(()=>store.ValidateCandidateInvitation(first.Code,first.Phone));
        var digest=store.ValidateCandidateInvitation(second.Code,second.Phone);
        clock.Now=clock.Now.AddDays(7);
        Assert.ThrowsException<InvalidOperationException>(()=>store.RedeemCandidateInvitation(digest,second.Phone));
        Assert.IsFalse(store.CandidateRoster().Single().Activated);
    }
    [TestMethod] public async Task ConcurrentRedeemHasOnlyOneWinner()
    {
        var invite=Issue();
        string digest=store.ValidateCandidateInvitation(invite.Code,invite.Phone);
        async Task<bool> Attempt()=>await Task.Run(()=>
        {
            try { store.RedeemCandidateInvitation(digest,invite.Phone);return true; }
            catch(InvalidOperationException){return false;}
            catch(SqliteException){return false;}
        });
        bool[] results=await Task.WhenAll(Attempt(),Attempt());
        Assert.AreEqual(1,results.Count(x=>x));
        Assert.IsTrue(store.CandidateRoster().Single().Activated);
    }
    [TestMethod] public void InvalidOrRepeatedIdentityIsRejectedBeforeWrite()
    {
        Assert.ThrowsException<ArgumentException>(()=>store.IssueCandidateInvites([new("123456789012","0900000001")],"admin"));
        Assert.ThrowsException<ArgumentException>(()=>store.IssueCandidateInvites([new("CC-MAU-A","0900000001"),new("CC-MAU-A","0900000002")],"admin"));
        Assert.AreEqual(0,store.CandidateRoster().Count);
        Assert.AreEqual(2,CandidateRosterImport.ParseText(CandidateRosterImport.Template).Count);
        Assert.ThrowsException<ArgumentException>(()=>CandidateRosterImport.ParseText("CCCD_MAU,DIEN_THOAI_MAU\nCC-MAU-A,900000001"));
        Assert.ThrowsException<ArgumentException>(()=>CandidateRosterImport.ParseText("CCCD_MAU,DIEN_THOAI_MAU\nCC-MAU-A,0900000001\nCC-MAU-A,0900000002"));
    }
    [TestMethod] public void OtpExpiresAndCannotBeReused()
    {
        var otp=new CandidateStartOtp(clock);
        var c=otp.Issue(0,"hash","0900000001");
        Assert.AreEqual(c,otp.Issue(0,"hash","0900000001"));
        Assert.IsNotNull(otp.Confirm(c.Ticket,c.Code));
        Assert.IsNull(otp.Confirm(c.Ticket,c.Code));
        c=otp.Issue(0,"hash","0900000001");
        clock.Now=clock.Now.AddMinutes(3);
        Assert.IsNull(otp.Confirm(c.Ticket,c.Code));
    }

    [TestMethod] public void CandidateUsernameIsPerIntakeAndLoginSurvivesRestart()
    {
        var invite=Issue();
        var data=store.InvitationForSignup(invite.Code)!.Value;
        Assert.AreEqual(invite.Phone,data.Phone);
        const string pass="only-for-this-demo";
        var login=CandidateLogin.Create("Minh.Anh26",pass,pass)!;
        var own=store.TryRedeemCandidateInvitation(data.Digest,data.Phone,login)!.Identity;
        Assert.IsNull(store.InvitationForSignup(invite.Code));
        var reopened=new SqliteWorkspaceStore(Path.Combine(dir,"demo.sqlite3"),clock);
        Assert.AreEqual(own,reopened.AuthenticateCandidate(" MINH.ANH26 ",pass));
        Assert.IsNull(reopened.AuthenticateCandidate("minh.anh26",pass+"x"));
        Assert.IsNull(reopened.AuthenticateCandidate("unknown",pass));
        var second=Issue("CC-MAU-OTHER");
        var next=store.InvitationForSignup(second.Code)!.Value;
        var duplicate=CandidateLogin.Create("minh.anh26",pass,pass)!;
        Assert.AreNotEqual(duplicate.Hash,login.Hash);
        Assert.IsNull(store.TryRedeemCandidateInvitation(next.Digest,next.Phone,duplicate));
        Assert.IsNotNull(store.InvitationForSignup(second.Code));
        var retry=CandidateLogin.Create("other_26",pass,pass)!;
        Assert.IsNotNull(store.TryRedeemCandidateInvitation(next.Digest,next.Phone,retry));
        Assert.AreEqual(own,store.AuthenticateCandidate("minh.anh26",pass));
        var other=store.SaveIntake(new Intake(-1,"Đợt khác",clock.Now.AddDays(-1),clock.Now.AddDays(1),true,0),"admin");
        var scope=store.ForIntake(other.Id);
        scope.LoadOrCreate();
        Assert.IsNull(scope.AuthenticateCandidate("minh.anh26",pass));
    }

    [TestMethod] public void InvalidSignupAndSupersededTicketsCannotCreateAccounts()
    {
        const string pass="only-for-this-demo";
        Assert.IsNull(CandidateLogin.Create("abc",pass,pass));
        Assert.IsNull(CandidateLogin.Create("abc xyz",pass,pass));
        Assert.IsNull(CandidateLogin.Create("abcde",pass,pass+"x"));
        Assert.IsNull(CandidateLogin.Create("abcde","short","short"));
        var otp=new CandidateStartOtp(clock);
        var a=otp.Issue(0,"digest","0900000001",CandidateLogin.Create("first",pass,pass));
        var b=otp.Issue(0,"digest","0900000001",CandidateLogin.Create("second",pass,pass));
        Assert.IsNull(otp.Confirm(a.Ticket,a.Code));
        Assert.AreEqual("second",otp.Confirm(b.Ticket,b.Code)!.Login!.Key);
        Assert.IsNull(otp.Confirm(b.Ticket,b.Code));
    }

    private CandidateReceipt MakeAccount(string id,string key)
    {
        var invite=Issue(id);
        var data=store.InvitationForSignup(invite.Code)!.Value;
        var login=CandidateLogin.Create(key,"first-demo-pass","first-demo-pass")!;
        return store.TryRedeemCandidateInvitation(data.Digest,data.Phone,login)!;
    }

    [TestMethod] public void PasswordChangeIsScopedAndInvalidatesBothOldSecrets()
    {
        var ticket=MakeAccount("CC-MAU-PASS","test_user");
        var owner=ticket.Identity;
        Assert.AreEqual("test_user",store.CandidateUsername(owner));
        Assert.IsNull(store.ChangeCandidatePassword(owner,"incorrect-current","second-demo-pass","second-demo-pass"));
        Assert.IsNull(store.ChangeCandidatePassword(owner,"first-demo-pass","first-demo-pass","first-demo-pass"));
        Assert.IsNull(store.ChangeCandidatePassword(owner,"first-demo-pass","second-demo-pass","mismatch"));
        Assert.AreEqual(owner,store.ResolveCandidateAccess(ticket.AccessCode,out var stamp));
        var updated=store.ChangeCandidatePassword(owner,"first-demo-pass","second-demo-pass","second-demo-pass")!;
        Assert.IsFalse(store.CurrentCandidateStamp(owner,stamp!));
        Assert.IsNull(store.AuthenticateCandidate("test_user","first-demo-pass"));
        Assert.IsNull(store.ResolveCandidateAccess(ticket.AccessCode));
        Assert.AreEqual(owner,store.AuthenticateCandidate("test_user","second-demo-pass"));
        Assert.AreEqual(owner,store.ResolveCandidateAccess(updated.AccessCode));
        Assert.AreEqual("CC-MAU-PASS",store.ApprovedIdentity(owner));
    }

    [TestMethod] public void RevokingSessionsOnlyAffectsTheSelectedFileAndIntake()
    {
        var accounts=new DemoAccounts();
        var owner=new CandidateIdentity("WEB-ONE","0900000001");
        var a=accounts.OpenCandidateSession(owner)!;
        var b=accounts.OpenCandidateSession(owner)!;
        var other=accounts.OpenCandidateSession(new("WEB-TWO",owner.Phone))!;
        var different=accounts.OpenCandidateSession(owner,2)!;
        accounts.ForgetCandidateSessions(owner,0);
        Assert.IsFalse(accounts.IsActive(a));
        Assert.IsFalse(accounts.IsActive(b));
        Assert.IsTrue(accounts.IsActive(other));
        Assert.IsTrue(accounts.IsActive(different));
    }

    [TestMethod] public void RecoveryNeedsTheCorrectAccountAndSingleUseReceipt()
    {
        var a=MakeAccount("CC-MAU-REC-A","candidate.a");
        var b=MakeAccount("CC-MAU-REC-B","candidate.b");
        const string pass="reset-demo-pass";
        Assert.IsNull(store.RecoverCandidatePassword("candidate.a",b.AccessCode,pass,pass));
        Assert.IsNull(store.RecoverCandidatePassword("candidate.a",a.Identity.ApplicantId,pass,pass));
        Assert.IsNull(store.RecoverCandidatePassword("candidate.a",a.AccessCode,pass,"mismatch"));
        Assert.IsNull(store.RecoverCandidatePassword("candidate.a",a.AccessCode,"first-demo-pass","first-demo-pass"));
        var result=store.RecoverCandidatePassword("Candidate.A",a.AccessCode,pass,pass)!;
        Assert.IsNull(store.RecoverCandidatePassword("candidate.a",a.AccessCode,"another-pass","another-pass"));
        Assert.IsNull(store.ResolveCandidateAccess(a.AccessCode));
        Assert.IsNull(store.AuthenticateCandidate("candidate.a","first-demo-pass"));
        Assert.AreEqual(a.Identity,store.ResolveCandidateAccess(result.AccessCode));
        Assert.AreEqual(a.Identity,store.AuthenticateCandidate("candidate.a",pass));
        Assert.AreEqual(b.Identity,store.ResolveCandidateAccess(b.AccessCode));
        Assert.AreEqual(b.Identity,store.AuthenticateCandidate("candidate.b","first-demo-pass"));
    }

    [TestMethod] public void LegacyGrantStillOpensButCannotBeUsedToClaimAnAccount()
    {
        var legacy=store.CreateCandidateAccess("0900000001");
        Assert.IsNull(store.CandidateUsername(legacy.Identity));
        Assert.IsNull(store.RecoverCandidatePassword("unknown",legacy.AccessCode,"demo-pass-123","demo-pass-123"));
        Assert.AreEqual(legacy.Identity,store.ResolveCandidateAccess(legacy.AccessCode));
    }

    [TestMethod] public void DevicesUsePublicReferencesAndCannotEndAnotherFileOrTheCurrentSession()
    {
        var accounts=new DemoAccounts(clock);
        var a=new CandidateIdentity("WEB-A","0900000001");
        var current=accounts.OpenCandidateSession(a,0,"Mozilla Windows Chrome/1 <script>")!;
        var other=accounts.OpenCandidateSession(a,0,"Android Firefox/2")!;
        var outside=accounts.OpenCandidateSession(a,1)!;
        var separate=accounts.OpenCandidateSession(new("WEB-B",a.Phone))!;
        var views=accounts.CandidateDevices(current);
        Assert.AreEqual(2,views.Count);
        Assert.IsTrue(views[0].Current);
        Assert.AreEqual("Chrome · Windows",views[0].Device);
        Assert.AreEqual("Firefox · Android",views[1].Device);
        Assert.AreEqual(0,accounts.EndOtherSessions(current,views[0].Reference));
        Assert.AreEqual(0,accounts.EndOtherSessions(current,accounts.CandidateDevices(separate)[0].Reference));
        Assert.AreEqual(1,accounts.EndOtherSessions(current,views[1].Reference));
        Assert.IsFalse(accounts.IsActive(other));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.EndOtherSessions(other,null));
        accounts.OpenCandidateSession(a);
        accounts.OpenCandidateSession(a);
        Assert.AreEqual(2,accounts.EndOtherSessions(current,null));
        Assert.IsTrue(accounts.IsActive(current) && accounts.IsActive(outside) && accounts.IsActive(separate));
        clock.Now=clock.Now.AddMinutes(31);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.CandidateDevices(current));
    }

    [TestMethod] public void RecoveryDeskRequiresAdminCorrectIntakeAndVerifiedRosterPair()
    {
        var owner=MakeAccount("CC-MAU-DESK","demo.desk");
        var accounts=new DemoAccounts(clock);
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        var other=accounts.SignIn("admin","QuanTri!Demo22",1)!;
        var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
        var candidate=accounts.OpenCandidateSession(owner.Identity)!;
        foreach(var user in new[]{other,staff,candidate})
            Assert.ThrowsException<UnauthorizedAccessException>(()=>store.IssueAssistedCode(user,accounts,"demo.desk","CC-MAU-DESK",true));
        Assert.IsNull(store.IssueAssistedCode(admin,accounts,"demo.desk","CC-MAU-DESK",false));
        Assert.IsNull(store.IssueAssistedCode(admin,accounts,"demo.desk","CC-MAU-OTHER",true));
        accounts.Revoke(admin);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.IssueAssistedCode(admin,accounts,"demo.desk","CC-MAU-DESK",true));
    }

    [TestMethod] public void AssistedCodeExpiresIsReplacedAndDoesNotGrantDirectAccess()
    {
        var owner=MakeAccount("CC-MAU-HELP","help.demo");
        var accounts=new DemoAccounts(clock);
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        AssistedCode Grant()=>store.IssueAssistedCode(admin,accounts,"HELP.demo","CC-MAU-HELP",true)!;
        const string next="new-demo-password";
        var first=Grant();
        Assert.IsNull(store.ResolveCandidateAccess(first.Value));
        Assert.IsNull(store.RecoverCandidatePassword("help.demo",first.Value,next,next));
        Assert.IsNull(store.RedeemAssistedCode("help.demo",owner.AccessCode,next,next));
        clock.Now=clock.Now.AddMinutes(15);
        Assert.IsNull(store.RedeemAssistedCode("help.demo",first.Value,next,next));
        var second=Grant();
        var third=Grant();
        Assert.IsNull(store.RedeemAssistedCode("help.demo",second.Value,next,next));
        Assert.IsNull(store.RedeemAssistedCode("help.demo",third.Value,next,"wrong"));
        Assert.AreEqual(owner.Identity,store.ResolveCandidateAccess(owner.AccessCode));
        var updated=store.RedeemAssistedCode("help.demo",third.Value,next,next)!;
        Assert.IsNull(store.ResolveCandidateAccess(owner.AccessCode));
        Assert.IsNull(store.AuthenticateCandidate("help.demo","first-demo-pass"));
        Assert.AreEqual(owner.Identity,store.AuthenticateCandidate("help.demo",next));
        Assert.AreEqual(owner.Identity,store.ResolveCandidateAccess(updated.AccessCode));
        Assert.IsNull(store.RedeemAssistedCode("help.demo",third.Value,"other-password","other-password"));
        var last=Grant();
        Assert.IsNotNull(store.ChangeCandidatePassword(owner.Identity,next,"other-password","other-password"));
        Assert.IsNull(store.RedeemAssistedCode("help.demo",last.Value,next,next));
    }
}
