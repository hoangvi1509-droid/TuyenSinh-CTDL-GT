using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using TuyenSinh.Web.Services;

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
}
