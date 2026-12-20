using System.Security.Claims;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class RecoveryTests
{
    private sealed class Clock:TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private readonly Clock clock=new();
    private string folder=null!;
    private SqliteWorkspaceStore store=null!;
    private CandidateWorkspace portal=null!;
    private DemoAccounts accounts=null!;
    private ClaimsPrincipal candidate=null!,officer=null!;
    private StaffReviewWorkflow flow=null!;
    private Applicant a=null!;
    private long version;
    private DemoPhoneVerification otp=null!;
    private static string Handle()=>Guid.NewGuid().ToString("N");
    private static ReviewWork Work()=>new(new(){RelationshipReviewed=true},new("","","","",0,0,0),new("","","","",""),false,false,false,"Ghi chú thử");

    [TestInitialize] public void Open()
    {
        folder=Path.Combine(Path.GetTempPath(),"ts-recover-"+Guid.NewGuid().ToString("N"));
        store=new(Path.Combine(folder,"test.sqlite3"),clock);
        version=store.Save(new AdmissionWorkspace(),store.LoadOrCreate().Version,true);
        accounts=new(clock,store);
        portal=new(store,accounts);flow=new(store,accounts);
        var own=store.CreateCandidateAccess("0900000001").Identity;
        candidate=accounts.OpenCandidateSession(own)!;
        officer=accounts.SignIn("canbo","CanBo!Demo22")!;
        var f=Exam2026.Sample();f.Identity="CC-MAU-REC";
        var y=f.Years[2];
        a=new(own.ApplicantId,"Hồ sơ thử","Nhóm A",y.Marks[0]!.Value,y.Marks[1]!.Value,y.Marks[2]!.Value,false,
            Registration:new("2008-01-01",y.School,own.Phone,RegistrationRules.NoPriority,f));
        otp=new();
        Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,own.Phone),a.Id,own.Phone));
    }
    [TestMethod] public void SnapshotDoesNotKeepOldAccessAfterReset()
    {
        var sent=portal.Submit(candidate,version,a,otp,requestId:Guid.NewGuid());
        Assert.AreEqual(sent.Receipt,portal.Load(candidate).Receipt);
        store.Save(new AdmissionWorkspace(),sent.Version,true);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Load(candidate));
        Assert.IsFalse(store.HasCandidateAccess(new(a.Id,a.Registration!.Phone)));
    }

    [TestMethod] public async Task ConcurrentReadersSeeTheirOwnReceiptAndIndependentForms()
    {
        var sent=portal.Submit(candidate,version,a,otp,requestId:Guid.NewGuid());
        var empty=accounts.OpenCandidateSession(store.CreateCandidateAccess("0900000002").Identity)!;
        var tasks=Enumerable.Range(0,12).Select(i=>Task.Run(()=>portal.Load(i%2==0?candidate:empty))).ToArray();
        var results=await Task.WhenAll(tasks);
        for(int i=0;i<results.Length;i++)
        {
            Assert.AreEqual(sent.Version,results[i].Version);
            if(i%2==0)
            {
                Assert.AreEqual(sent.Receipt,results[i].Receipt);
                Assert.AreEqual(a.Id,results[i].Applicant?.Id);
                Assert.AreEqual(1,results[i].QueuePosition);
            }
            else
            {
                Assert.IsNull(results[i].Applicant);Assert.IsNull(results[i].Receipt);
                Assert.IsNull(results[i].QueuePosition);
            }
        }
        Assert.AreNotSame(results[0].Applicant!.Registration!.Form2026,results[2].Applicant!.Registration!.Form2026);
    }
    private UploadPart FilePart(string name,byte end)=>new(name,"Chứng từ khác",[37,80,68,70,45,end]);
    [TestMethod] public void BatchDuplicateRollsBackEveryFile()
    {
        var result=portal.Submit(candidate,version,a,otp);
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveBatch(candidate,accounts,result.Version,a.Id,1,[FilePart("a.pdf",1),FilePart("b.pdf",1)]));
        Assert.AreEqual(0,store.Documents(result.Version,a.Id).Count);
        Assert.AreEqual(2,store.SaveBatch(candidate,accounts,result.Version,a.Id,1,[FilePart("a.pdf",1),FilePart("b.pdf",2)]));
        Assert.ThrowsException<ArgumentException>(()=>store.SaveBatch(candidate,accounts,result.Version,a.Id,1,[FilePart("c.pdf",3),FilePart("d.png",4)]));
        Assert.AreEqual(2,store.Documents(result.Version,a.Id).Count);
    }
    [TestMethod] public void BatchIsScopedAndBounded()
    {
        var result=portal.Submit(candidate,version,a,otp);
        var other=accounts.OpenCandidateSession(store.CreateCandidateAccess("0900000002").Identity)!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.SaveBatch(other,accounts,result.Version,a.Id,1,[FilePart("a.pdf",1)]));
        Assert.ThrowsException<ArgumentException>(()=>store.SaveBatch(candidate,accounts,result.Version,a.Id,1,Enumerable.Repeat(FilePart("a.pdf",1),9).ToArray()));
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveBatch(candidate,accounts,result.Version,a.Id,2,[FilePart("a.pdf",1)]));
    }
    [TestMethod] public async Task TwoTabsCannotInsertTheSameBytesTwice()
    {
        var result=portal.Submit(candidate,version,a,otp);
        var attempts=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>Task.Run(()=>
        {
            try{return store.SaveBatch(candidate,accounts,result.Version,a.Id,1,[FilePart(i+".pdf",1)]);}
            catch(InvalidOperationException){return 0;}
        })));
        Assert.AreEqual(1,attempts.Sum());
        Assert.AreEqual(1,store.Documents(result.Version,a.Id).Count);
    }
    [TestCleanup] public void Close()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if(Directory.Exists(folder))Directory.Delete(folder,true);
    }

    [TestMethod] public void RetriedSubmissionReturnsReceiptWithoutReusingOtpOrEnqueuingTwice()
    {
        var key=Guid.NewGuid();
        var sent=portal.Submit(candidate,version,a,otp,requestId:key);
        var reopened=new CandidateWorkspace(new(Path.Combine(folder,"test.sqlite3"),clock),accounts);
        var replay=reopened.Submit(candidate,version,a,new DemoPhoneVerification(),requestId:key);
        Assert.IsNotNull(sent.Receipt);
        Assert.AreEqual(sent.Receipt,replay.Receipt);Assert.AreEqual(version+1,replay.Version);
        Assert.AreEqual(1,store.LoadOrCreate().Workspace.Pending().Length);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(candidate,version,a with {Name="Thay đổi"},otp,requestId:key));
        var other=accounts.OpenCandidateSession(store.CreateCandidateAccess("0900000002").Identity)!;
        Assert.IsNull(portal.Load(other).Receipt);
    }
    [TestMethod] public void SupplementHasIndependentReceiptAndReplayDoesNotChangeHistory()
    {
        var sent=portal.Submit(candidate,version,a,otp);
        var hold=flow.ClaimNext(officer);
        var reviewed=flow.Complete(officer,sent.Version,hold.Token,a.Id,1,new(null,null),"");
        var key=Guid.NewGuid();
        var once=portal.Supplement(candidate,reviewed.Saved.Version,"Bổ sung",key);
        var again=portal.Supplement(candidate,reviewed.Saved.Version,"Bổ sung",key);
        Assert.AreNotEqual(sent.Receipt,once.Receipt);
        Assert.AreEqual(once.Receipt,again.Receipt);
        Assert.AreEqual(once.Timeline.Count,again.Timeline.Count);
        Assert.AreEqual(once.Version,again.Version);
    }
    [TestMethod] public void ResumeIsSessionBoundRotatesTokenAndClearsConfirmation()
    {
        portal.Submit(candidate,version,a,otp);
        var hold=flow.ClaimNext(officer);string tab=Handle(),next=Handle();
        flow.SaveWork(officer,hold.Token,tab,Work());
        var other=accounts.SignIn("canbo","CanBo!Demo22")!;
        Assert.IsNull(flow.Resume(other,tab,Handle()));
        var resumed=flow.Resume(officer,tab,next)!;
        Assert.AreEqual("Ghi chú thử",resumed.Draft.Note);
        Assert.IsFalse(resumed.Draft.Form.RelationshipReviewed);
        Assert.IsNull(flow.Resume(officer,tab,Handle()));
        Assert.ThrowsException<InvalidOperationException>(()=>flow.Renew(officer,hold.Token));
        flow.Release(officer,resumed.Token);
        flow.ClaimNext(officer);
        Assert.IsNull(flow.Resume(officer,next,Handle()));
    }
    [TestMethod] public void ExpiredOrRevokedWorkCannotReturn()
    {
        portal.Submit(candidate,version,a,otp);
        var ticket=flow.ClaimNext(officer);var key=Handle();
        flow.SaveWork(officer,ticket.Token,key,Work());
        clock.Now=clock.Now.AddMinutes(5);
        Assert.IsNull(flow.Resume(officer,key,Handle()));
        var again=flow.ClaimNext(officer);flow.SaveWork(officer,again.Token,key,Work());
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        var access=new IntakeAccess(store,accounts);
        access.Set(admin,access.List(admin,0).Single(x=>x.Officer=="canbo"),false);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>flow.Resume(officer,key,Handle()));
    }
}
