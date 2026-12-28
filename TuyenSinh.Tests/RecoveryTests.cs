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
        otp=new(clock);
        Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,own.Phone),a.Id,own.Phone));
    }
    [TestMethod] public async Task ConcurrentFirstSubmissionsAndReplayUseOneQueue()
    {
        var other=store.CreateCandidateAccess("0900000001").Identity;
        var login=accounts.OpenCandidateSession(other)!;
        var data=Exam2026.Sample();data.Identity="CC-MAU-NEW";
        var b=a with {Id=other.ApplicantId,Registration=a.Registration! with {Form2026=data}};
        var otp2=new DemoPhoneVerification(clock);
        Assert.IsTrue(otp2.Confirm(otp2.Issue("Demo@12345",b.Id,other.Phone),b.Id,other.Phone));
        Guid key=Guid.NewGuid();
        CandidateView First()=>portal.Submit(candidate,version,a,otp,requestId:key,firstSubmission:true);
        var tasks=await Task.WhenAll(Task.Run(First),Task.Run(First),
            Task.Run(()=>portal.Submit(login,version,b,otp2,firstSubmission:true)));
        Assert.AreEqual(tasks[0].Receipt,tasks[1].Receipt);
        Assert.AreNotEqual(tasks[0].Receipt,tasks[2].Receipt);
        var after=store.LoadOrCreate();
        Assert.AreEqual(version+2,after.Version);
        CollectionAssert.AreEquivalent(new[]{a.Id,b.Id},after.Workspace.Pending());
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(candidate,version,a,otp,firstSubmission:true));
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(candidate,version,a with {Name="Khác"},otp,requestId:key,firstSubmission:true));
    }

    [TestMethod] public void FirstSubmissionRequiresValidOtpAndCurrentDraft()
    {
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(candidate,version,a,otp,"stale",firstSubmission:true));
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(candidate,version,a,new DemoPhoneVerification(clock),firstSubmission:true));
        Assert.AreEqual(version,store.LoadOrCreate().Version);
        Assert.IsNotNull(portal.Submit(candidate,version,a,otp,firstSubmission:true).Receipt);
    }

    [TestMethod] public void TrafficOnlyForCurrentAdminAndExactFiveMinuteIntervals()
    {
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        var key=Guid.NewGuid();
        portal.Submit(candidate,version,a,otp,requestId:key,firstSubmission:true);
        portal.Submit(candidate,version,a,otp,requestId:key,firstSubmission:true);
        var d=store.Traffic(admin,accounts);
        Assert.AreEqual(1,d.Received);Assert.AreEqual(0,d.Completed);Assert.AreEqual(1,d.Series[11].Received);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.Traffic(officer,accounts));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.Traffic(candidate,accounts));
        clock.Now=clock.Now.AddSeconds(299);
        Assert.AreEqual(1,store.Traffic(admin,accounts).Series[11].Received);
        clock.Now=clock.Now.AddSeconds(1);
        Assert.AreEqual(1,store.Traffic(admin,accounts).Series[10].Received);
        clock.Now=clock.Now.AddMinutes(55);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.Traffic(admin,accounts));
        var fresh=accounts.SignIn("admin","QuanTri!Demo22")!;
        Assert.AreEqual(0,store.Traffic(fresh,accounts).Received);
    }
    [TestMethod] public void PendingLeadIsNotCountedAsCompleted()
    {
        var (admin,row)=ProposeOne();
        var before=store.Traffic(admin,accounts);
        Assert.AreEqual(1,before.Lead);Assert.AreEqual(0,before.Completed);Assert.AreEqual(0,before.Held);
        store.DecideProposal(admin,accounts,row.Ticket,true,Why);
        var after=store.Traffic(admin,accounts);
        Assert.AreEqual(0,after.Lead);Assert.AreEqual(1,after.Completed);Assert.AreEqual(1,after.Series[11].Completed);
        Assert.AreEqual(12,after.Series.Length);
    }

    private ClaimsPrincipal EnableLead()
    {
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        store.ConfigureLead(admin,accounts,store.Board(admin,accounts).Policy,"admin");
        return admin;
    }
    private (ClaimsPrincipal Admin,ProposalRow Row) ProposeOne()
    {
        var admin=EnableLead();
        var sent=portal.Submit(candidate,version,a,otp);version=sent.Version;
        var t=flow.ClaimNext(officer);
        var proposed=flow.Complete(officer,version,t.Token,a.Id,1,new(null,null),Why);
        Assert.IsTrue(proposed.AwaitingLead);
        Assert.AreEqual(FileStatus.Pending,proposed.Applicant.Status);
        return (admin,store.Board(admin,accounts).Rows.Single());
    }
    [TestMethod] public void ProposedResultNotVisibleOrAssignableBeforeApproval()
    {
        var (admin,row)=ProposeOne();
        var own=portal.Load(candidate);
        Assert.IsTrue(own.AwaitingLead);
        Assert.AreEqual(0,own.Rounds.Count);
        Assert.IsNull(own.Applicant!.Check);
        Assert.IsNull(flow.Load(officer).NextId);
        Assert.AreEqual(1,store.ReadPulse(admin,accounts).AwaitingLead);
        Assert.AreEqual(0,store.ReadPulse(admin,accounts).Waiting);
        Assert.ThrowsException<InvalidOperationException>(()=>flow.ClaimNext(officer));
        Assert.ThrowsException<InvalidOperationException>(()=>flow.ClaimNext(admin));
        var tab=Guid.NewGuid();store.Route(officer,accounts,tab);
        clock.Now=clock.Now.AddSeconds(4);Assert.IsNull(store.Route(officer,accounts,tab).Ticket);
        Assert.AreEqual(a.Id,store.OpenProposal(admin,accounts,row.Ticket).File.Id);
    }
    [TestMethod] public void StageRequiresIndependentAuthorizedDecision()
    {
        var (admin,row)=ProposeOne();
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.OpenProposal(candidate,accounts,row.Ticket));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.DecideProposal(officer,accounts,row.Ticket,true,Why));
        Assert.ThrowsException<ArgumentException>(()=>store.DecideProposal(admin,accounts,row.Ticket,true,""));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.ConfigureLead(officer,accounts,new("admin",1),""));
        store.DecideProposal(admin,accounts,row.Ticket,true,Why);
        var sent=portal.Load(candidate);
        Assert.IsFalse(sent.AwaitingLead);Assert.AreEqual(1,sent.Rounds.Count);
        Assert.AreEqual(FileStatus.NeedsCorrection,sent.Applicant!.Status);
        Assert.ThrowsException<InvalidOperationException>(()=>store.DecideProposal(admin,accounts,row.Ticket,true,Why));
    }
    [TestMethod] public void ReturnReopensWithoutPublishingOrLosingPlace()
    {
        var (admin,row)=ProposeOne();
        store.DecideProposal(admin,accounts,row.Ticket,false,Why);
        Assert.AreEqual(0,portal.Load(candidate).Rounds.Count);
        var t=flow.ClaimNext(officer);
        Assert.AreEqual(Why,flow.Load(officer,t.Token).ReturnReason);
        Assert.IsTrue(flow.Complete(officer,version,t.Token,a.Id,1,new(null,null),"").AwaitingLead);
        var fresh=store.Board(admin,accounts).Rows.Single();
        Assert.AreNotEqual(row.Ticket,fresh.Ticket);
        store.DecideProposal(admin,accounts,fresh.Ticket,true,Why);
        Assert.AreEqual(1,portal.Load(candidate).Rounds.Count);
    }
    [TestMethod] public void ChangedEvidenceForcesReturn()
    {
        var (admin,row)=ProposeOne();
        var file=PracticeProfiles.Pictures(PracticeCase.MinhAnh).First();
        store.AddDocument(version,a.Id,1,file.Kind,file.Name,file.Bytes);
        Assert.IsTrue(store.OpenProposal(admin,accounts,row.Ticket).NewDocuments);
        Assert.ThrowsException<InvalidOperationException>(()=>store.DecideProposal(admin,accounts,row.Ticket,true,Why));
        store.DecideProposal(admin,accounts,row.Ticket,false,Why);
        Assert.AreEqual(0,portal.Load(candidate).Rounds.Count);
    }
    [TestMethod] public void NoBypassByDisablingReassigningOrArchiving()
    {
        var (admin,row)=ProposeOne();
        var p=store.Board(admin,accounts).Policy;
        Assert.ThrowsException<InvalidOperationException>(()=>store.ConfigureLead(admin,accounts,p,""));
        Assert.ThrowsException<InvalidOperationException>(()=>store.ConfigureLead(admin,accounts,p,"canbo"));
        var ws=store.LoadOrCreate().Workspace;ws.Archive(a.Id);
        Assert.ThrowsException<InvalidOperationException>(()=>store.Save(ws,version));
        Assert.AreEqual(row,store.Board(admin,accounts).Rows.Single());
    }
    [TestMethod] public void DelegatedLeaderAndStalePolicy()
    {
        var (admin,row)=ProposeOne();
        var p=store.Board(admin,accounts).Policy;
        store.ConfigureLead(admin,accounts,p,"canbo2");
        Assert.ThrowsException<InvalidOperationException>(()=>store.ConfigureLead(admin,accounts,p,"admin"));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.DecideProposal(admin,accounts,row.Ticket,true,Why));
        var other=accounts.SignIn("canbo2","CanBo2!Demo22")!;
        store.DecideProposal(other,accounts,row.Ticket,true,Why);
        Assert.AreEqual(1,portal.Load(candidate).Rounds.Count);
    }
    [TestMethod] public void ActiveLeasePreventsWorkflowSwitch()
    {
        portal.Submit(candidate,version,a,otp);
        flow.ClaimNext(officer);
        Assert.ThrowsException<InvalidOperationException>(()=>EnableLead());
    }
    private const string Why="Đề nghị kiểm tra trang một của học bạ.";
    private ReviewRound FirstReview()
    {
        var sent=portal.Submit(candidate,version,a,otp);
        var ticket=flow.ClaimNext(officer);
        var review=flow.Complete(officer,sent.Version,ticket.Token,a.Id,1,new(null,null),"");
        version=review.Saved.Version;
        return review.Saved.Workspace.ReviewHistory(a.Id).Single();
    }
    [TestMethod] public void AppealRequiresCurrentRoundAndOneRequest()
    {
        var r=FirstReview();
        Assert.ThrowsException<ArgumentException>(()=>store.FileAppeal(candidate,accounts,1,r.Sequence,"  "));
        Assert.ThrowsException<InvalidOperationException>(()=>store.FileAppeal(candidate,accounts,2,r.Sequence,Why));
        Assert.ThrowsException<InvalidOperationException>(()=>store.FileAppeal(candidate,accounts,1,r.Sequence+1,Why));
        store.FileAppeal(candidate,accounts,1,r.Sequence,Why);
        Assert.ThrowsException<InvalidOperationException>(()=>store.FileAppeal(candidate,accounts,1,r.Sequence,Why));
        Assert.AreEqual(1,store.AppealInbox(officer,accounts).Length);
    }
    [TestMethod] public void OtherCandidateAndRevokedOfficerCannotRead()
    {
        var r=FirstReview();store.FileAppeal(candidate,accounts,1,r.Sequence,Why);
        var other=accounts.OpenCandidateSession(store.CreateCandidateAccess("0900000002").Identity)!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.AppealHistory(other,accounts,a.Id));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.AppealInbox(candidate,accounts));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.HandleAppeal(candidate,accounts,a.Id,r.Sequence,AppealAction.Take));
        accounts.Revoke(officer);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.AppealHistory(officer,accounts,a.Id));
    }
    [TestMethod] public void DecisionNeedsOwnershipAndIsFinal()
    {
        var r=FirstReview();store.FileAppeal(candidate,accounts,1,r.Sequence,Why);
        var second=accounts.SignIn("canbo2","CanBo2!Demo22")!;
        store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Take);
        Assert.ThrowsException<InvalidOperationException>(()=>store.HandleAppeal(second,accounts,a.Id,r.Sequence,AppealAction.Take));
        Assert.ThrowsException<InvalidOperationException>(()=>store.HandleAppeal(second,accounts,a.Id,r.Sequence,AppealAction.Confirm,Why));
        Assert.ThrowsException<ArgumentException>(()=>store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Confirm,"X"));
        store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Confirm,Why);
        var row=store.AppealHistory(candidate,accounts,a.Id).Cases.Single();
        Assert.AreEqual(AppealStep.Confirmed,row.Step);
        Assert.AreEqual("",row.Officer);
        Assert.AreEqual(0,store.AppealInbox(officer,accounts).Length);
        Assert.ThrowsException<InvalidOperationException>(()=>store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Recheck,Why));
        Assert.AreEqual(0,store.LoadOrCreate().Workspace.Pending().Length);
    }
    [TestMethod] public void RecheckPreservesFirstRoundAndLinksTheSecond()
    {
        var r=FirstReview();store.FileAppeal(candidate,accounts,1,r.Sequence,Why);
        store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Take);
        store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Recheck,Why);
        var snapshot=store.LoadOrCreate();
        Assert.AreEqual(a.Id,snapshot.Workspace.Pending().Single());
        Assert.IsTrue(snapshot.Workspace.CheckInvariant());
        var ticket=flow.ClaimNext(officer);
        var next=flow.Complete(officer,snapshot.Version,ticket.Token,a.Id,1,new(null,null),Why);
        var rows=next.Saved.Workspace.ReviewHistory(a.Id);
        Assert.AreEqual(2,rows.Count);
        Assert.AreEqual(r.Sequence,rows[0].Sequence);
        var item=store.AppealHistory(candidate,accounts,a.Id).Cases.Single();
        Assert.AreEqual(AppealStep.Reviewed,item.Step);
        Assert.AreEqual(rows[1].Sequence,item.FinalRound);
        store.FileAppeal(candidate,accounts,1,rows[1].Sequence,Why);
        Assert.AreEqual(2,store.AppealHistory(candidate,accounts,a.Id).Cases.Length);
    }
    [TestMethod] public void EditsInvalidateStaleRequestAndTrackChangedFields()
    {
        var r=FirstReview();store.FileAppeal(candidate,accounts,1,r.Sequence,Why);
        store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Take);
        var f=a.Registration!.Form2026!.Copy();f.Years[2].Marks[0]=7.5m;
        var edited=a with {Registration=a.Registration with {Form2026=f},Score1=7.5m};
        var phone=a.Registration.Phone;
        Assert.ThrowsException<InvalidOperationException>(()=>otp.Issue("Demo@12345",a.Id,phone));
        clock.Now=clock.Now.AddSeconds(31);
        Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,phone),a.Id,phone));
        portal.Submit(candidate,version,edited,otp);
        var data=store.AppealHistory(candidate,accounts,a.Id);
        Assert.AreEqual(AppealStep.Superseded,data.Cases.Single().Step);
        var field=data.Edits.Single().Items.Single();
        Assert.AreEqual("Lớp 12 · Toán · Cả năm",field.Field);
        Assert.AreEqual("8.4",field.Before);Assert.AreEqual("7.5",field.After);
        Assert.ThrowsException<InvalidOperationException>(()=>store.HandleAppeal(officer,accounts,a.Id,r.Sequence,AppealAction.Recheck,Why));
        Assert.AreEqual(2,store.LoadOrCreate().Workspace.Find(a.Id)!.Revision);
    }
    [TestMethod] public void ResetRemovesAppealRows()
    {
        var r=FirstReview();store.FileAppeal(candidate,accounts,1,r.Sequence,Why);
        store.Save(new AdmissionWorkspace(),version,true);
        Assert.AreEqual(0,store.AppealInbox(officer,accounts).Length);
        Assert.AreEqual(0,store.AppealHistory(officer,accounts,a.Id).Cases.Length);
    }
    [TestMethod] public void ReopenedCaseQueuesBehindExistingWork()
    {
        var r=FirstReview();var ws=store.LoadOrCreate().Workspace;
        ws.Add(new Applicant("A01","Tên mẫu","Nhóm A",8,8,8,true));
        ws.ReopenReview(a.Id,1,r.Sequence);
        CollectionAssert.AreEqual(new[]{"A01",a.Id},ws.Pending());
        Assert.ThrowsException<InvalidOperationException>(()=>ws.ReopenReview(a.Id,1,r.Sequence));
        Assert.IsTrue(AdmissionWorkspace.Restore(ws.SnapshotJson()).CheckInvariant());
    }
    [TestMethod] public void CompareShowsMissingAndSemesterMarksSeparately()
    {
        var r=a.Registration!;var f=r.Form2026!.Copy();
        f.Years[0].Term1Marks[3]=0;
        f.Years[0].Term2Marks[3]=6;
        var rows=FormEdits.Compare(a,a with {Registration=r with {Form2026=f}});
        Assert.AreEqual(2,rows.Length);
        Assert.AreEqual("—",rows[0].Before);
        Assert.AreEqual("0",rows[0].After);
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
