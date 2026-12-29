using System.IO.Compression;
using System.Xml.Linq;
using System.Security.Claims;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class StaffReviewWorkflowTests
{
    private string dir=null!;
    private SqliteWorkspaceStore store=null!;
    private DemoAccounts accounts=null!;
    private StaffReviewWorkflow workflow=null!;
    private ClaimsPrincipal first=null!,second=null!;
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now=new(2026,1,1,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private Clock clock=null!;
    [TestInitialize] public void Setup()
    {
        dir=Path.Combine(Path.GetTempPath(),"ts-v48-"+Guid.NewGuid().ToString("N"));
        clock=new();store=new(Path.Combine(dir,"demo.sqlite3"),clock);
        accounts=new(clock);workflow=new(store,accounts);
        first=accounts.SignIn("canbo","CanBo!Demo22")!;
        second=accounts.SignIn("canbo2","CanBo2!Demo22")!;
        var initial=store.LoadOrCreate();var ws=new AdmissionWorkspace();
        ws.Add(new Applicant("A","Hồ sơ mẫu A","Nhóm A",8,8,8,true));
        ws.Add(new Applicant("B","Hồ sơ mẫu B","Nhóm A",7,7,7,false));
        store.Save(ws,initial.Version,true);
    }
    [TestMethod] public void PulseTracksRealWorkAndHidesOtherOfficers()
    {
        var v=workflow.Load(first).Saved.Version;
        var t=Claim(first);
        Assert.AreEqual(1,store.ReadPulse(second,accounts).Waiting);
        Assert.AreEqual(0,store.ReadPulse(second,accounts).Officers.Length);
        workflow.Complete(first,v,t.Token,"A",1,null,"Kiểm tra mẫu");
        var p=store.ReadPulse(first,accounts);
        Assert.AreEqual(1,p.Officers.Single().Completed);
        Assert.AreEqual(60L,p.MinutesLeft!.Value);
    }
    [TestMethod] public void PulseExcludesExpiredHoldAndNonCompletions()
    {
        var t=Claim(first);
        clock.Now=clock.Now.AddMinutes(6);
        var p=store.ReadPulse(first,accounts);
        Assert.AreEqual(2,p.Waiting);
        Assert.AreEqual(0,p.InProgress);
        Assert.IsNull(p.MinutesLeft);
    }
    [TestMethod] public void PulseBoundsAndForecast()
    {
        var now=clock.Now;
        ReviewActivity At(int minutes)=>new(1,"A",1,"a","Ghi kết quả: Cần bổ sung",now.AddMinutes(minutes));
        var p=QueuePulse.Build(now,3,[At(-60),At(-59),At(-30),At(0),At(1)],[]);
        Assert.AreEqual(3,p.Officers.Single().Corrected);
        Assert.AreEqual(2,p.AfterThirty!.Value);
        Assert.AreEqual(60L,p.MinutesLeft!.Value);
        Assert.AreEqual(0L,QueuePulse.Build(now,0,[],[]).MinutesLeft!.Value);
    }
    [TestMethod] public void OfficerWindowUsesVietnamMidnightAndKeepsForecastAtOneHour()
    {
        var now=new DateTimeOffset(2026,12,29,0,15,0,Intake.Vietnam);
        ReviewActivity Done(int minutes,string id)=>new(1,id,1,"a","Ghi kết quả: Cần bổ sung",now.AddMinutes(minutes));
        ReviewActivity[] events=[Done(-16,"B"),Done(-15,"A"),Done(-5,"A"),Done(1,"C"),
            new(2,"C",1,"a","Gia hạn",now),Done(-9000,"D")];
        var day=QueuePulse.Build(now,3,events,[],period:WorkPeriod.Today);
        Assert.AreEqual(3,day.Completed);
        Assert.AreEqual(2,day.Officers.Single().Completed);
        Assert.AreEqual(1,day.Officers.Single().DistinctFiles);
        Assert.AreEqual(1,day.Officers.Single().RepeatResults);
        Assert.AreEqual(60L,day.MinutesLeft!.Value);
        var week=QueuePulse.Build(now,3,events,[],period:WorkPeriod.SevenDays);
        Assert.AreEqual(3,week.Officers.Single().Completed);
        Assert.AreEqual(2,week.Officers.Single().DistinctFiles);
    }
    [TestMethod] public void PersonalScopeExcludesOtherOfficersAndExpiredHolds()
    {
        var now=clock.Now;
        ReviewHold[] holds=[new("A",1,"a",now.AddSeconds(60)),new("B",1,"a",now),new("C",1,"b",now.AddMinutes(3))];
        var row=QueuePulse.Build(now,3,[],holds,"a",WorkPeriod.SevenDays).Officers.Single();
        Assert.AreEqual("a",row.Code);Assert.AreEqual(1,row.Active);
        Assert.AreEqual(1,row.Expiring);Assert.IsNull(row.Latest);
    }
    [TestMethod] public void ReadPulseFiltersOfficerDetailsAcrossEveryPeriod()
    {
        var v=workflow.Load(first).Saved.Version;
        var t=Claim(first);workflow.Complete(first,v,t.Token,"A",1,null,"Kiểm tra mẫu");
        foreach(var period in Enum.GetValues<WorkPeriod>())
        {
            Assert.AreEqual(0,store.ReadPulse(second,accounts,period).Officers.Length);
            var row=store.ReadPulse(first,accounts,period).Officers.Single();
            Assert.AreEqual(1,row.DistinctFiles);Assert.AreEqual(0,row.RepeatResults);
        }
    }
    private static Dictionary<string,string> Cells(byte[] data,int sheet)
    {
        using var zip=new ZipArchive(new MemoryStream(data));
        using var stream=zip.GetEntry($"xl/worksheets/sheet{sheet}.xml")!.Open();
        var doc=XDocument.Load(stream);
        XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        Assert.IsFalse(doc.Descendants(ns+"f").Any());
        return doc.Descendants(ns+"c").ToDictionary(c=>c.Attribute("r")!.Value,c=>c.Value);
    }

    [TestMethod] public void WorkloadRequiresLiveAdminInSameIntake()
    {
        var wrong=accounts.SignIn("admin","QuanTri!Demo22",1)!;
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        accounts.Revoke(admin);
        foreach(var actor in new[]{first,wrong,admin,new ClaimsPrincipal()})
            Assert.ThrowsException<UnauthorizedAccessException>(()=>store.ExportWorkload(actor,accounts,WorkPeriod.Hour));
        Assert.IsFalse(store.RecentEvents(0).Any(x=>x.Action.StartsWith("Xuất Excel công việc")));
    }
    [TestMethod] public void WorkloadIncludesActiveHoldsAndAuditsOnlyCodes()
    {
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        var v=workflow.Load(first).Saved.Version;
        var t=Claim(first);
        workflow.Complete(first,v,t.Token,"A",1,null,"Ghi chú riêng");
        var hold=Claim(second);
        var bytes=store.ExportWorkload(admin,accounts,WorkPeriod.SevenDays);
        var summary=Cells(bytes,1);
        Assert.AreEqual("1",summary["B6"]);Assert.AreEqual("1",summary["B10"]);
        var details=Cells(bytes,3);
        Assert.AreEqual("A",details["B2"]);Assert.AreEqual("1",details["C2"]);
        Assert.AreEqual("canbo2",details["A3"]);Assert.AreEqual("B",details["B3"]);
        Assert.AreEqual("Đang giữ",details["D3"]);Assert.AreEqual("",details["G3"]);
        Assert.IsFalse(details.Values.Any(x=>x.Contains("Hồ sơ mẫu")||x.Contains("Ghi chú riêng")||x.Contains(hold.Token)));
        Assert.IsTrue(store.RecentEvents(0).Any(x=>x.Action=="Xuất Excel công việc · 7 ngày gồm hôm nay"));
    }
    [TestMethod] public void WorkloadDeduplicatesAcrossOfficersAndNumbersEachOfficersOwnResults()
    {
        var now=new DateTimeOffset(2026,12,29,0,15,0,Intake.Vietnam);
        ReviewActivity Done(int id,string who,int minutes,string result="Cần bổ sung")=>
            new(id,"=ABC",id,who,"Ghi kết quả: "+result,now.AddMinutes(minutes));
        ReviewActivity[] log=[Done(4,"a",0,"ghi chú riêng"),Done(1,"a",-16),Done(2,"a",-15),Done(3,"b",0),
            Done(5,"b",1),new(6,"B",1,"a","Gia hạn",now)];
        ReviewHold[] holds=[new("C",1,"b",now)];
        var pulse=QueuePulse.Build(now,0,log,holds,period:WorkPeriod.Today);
        var data=WorkloadWorkbook.Create(store.CurrentIntake(),1,WorkPeriod.Today,pulse,log,holds);
        var summary=Cells(data,1);
        Assert.AreEqual("29/12/2026 00:00:00",summary["B4"]);
        Assert.AreEqual("3",summary["B6"]);Assert.AreEqual("1",summary["B7"]);
        Assert.AreEqual("1",summary["B8"]);Assert.AreEqual("0",summary["B10"]);
        var officers=Cells(data,2);
        Assert.AreEqual("1",officers["C2"]);Assert.AreEqual("1",officers["C3"]);
        var details=Cells(data,3);
        Assert.AreEqual("=ABC",details["B2"]);Assert.AreEqual("2",details["C2"]);
        Assert.AreEqual("1",details["G3"]);Assert.AreEqual("2",details["G4"]);
        Assert.AreEqual("Chưa phân loại",details["F4"]);Assert.IsFalse(details.ContainsKey("A5"));
    }
    [TestMethod] public void EmptyWorkloadExportsHeadersAndRejectsUnknownPeriod()
    {
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        var data=store.ExportWorkload(admin,accounts,WorkPeriod.Hour);
        Assert.AreEqual("0",Cells(data,1)["B6"]);
        Assert.IsFalse(Cells(data,2).ContainsKey("A2"));Assert.IsFalse(Cells(data,3).ContainsKey("A2"));
        Assert.ThrowsException<ArgumentOutOfRangeException>(()=>store.ExportWorkload(admin,accounts,(WorkPeriod)88));
    }
    [TestMethod] public void RevokedOfficerCannotRefresh()
    {
        accounts.Revoke(first);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.ReadPulse(first,accounts));
    }
    [TestMethod] public void FewerCompletionsWinsEvenAfterJoiningLater()
    {
        var v=workflow.Load(first).Saved.Version;var ticket=Claim(first);
        workflow.Complete(first,v,ticket.Token,"A",1,null,"Xong");
        var x=Guid.NewGuid();var y=Guid.NewGuid();
        Assert.IsNull(store.Route(first,accounts,x).Ticket);
        clock.Now=clock.Now.AddSeconds(1);
        Assert.IsNull(store.Route(second,accounts,y).Ticket);
        clock.Now=clock.Now.AddSeconds(3);
        Assert.IsNull(store.Route(first,accounts,x).Ticket);
        var winner=store.Route(second,accounts,y).Ticket!;
        Assert.AreEqual("B",winner.Hold.ApplicantId);
        Assert.IsTrue(workflow.Load(second,winner.Token).OwnsHold);
        Assert.IsFalse(workflow.Load(first,winner.Token).OwnsHold);
    }
    [TestMethod] public void TiedWorkUsesWaitingTimeThenOrdinalName()
    {
        Assert.IsNull(BalancedRouting.Choose([]));
        Assert.AreEqual("z",BalancedRouting.Choose([new("z",1,1),new("a",2,1)])!.Code);
        Assert.AreEqual("a",BalancedRouting.Choose([new("z",2,1),new("a",2,1)])!.Code);
    }
    [TestMethod] public void FreshTabCannotTakeOverUntilOldWaitExpires()
    {
        var x=Guid.NewGuid();var y=Guid.NewGuid();
        store.Route(first,accounts,x);
        Assert.ThrowsException<InvalidOperationException>(()=>store.Route(first,accounts,y));
        clock.Now=clock.Now.AddSeconds(12);
        Assert.IsNull(store.Route(first,accounts,y).Ticket);
        clock.Now=clock.Now.AddSeconds(3);
        Assert.AreEqual("A",store.Route(first,accounts,y).Ticket!.Hold.ApplicantId);
        Assert.ThrowsException<InvalidOperationException>(()=>store.Route(first,accounts,x));
    }
    [TestMethod] public void CancelAndRevokeCannotClaim()
    {
        var x=Guid.NewGuid();
        store.Route(first,accounts,x);store.Route(first,accounts,x,true);
        clock.Now=clock.Now.AddSeconds(3);
        Assert.IsNull(store.Route(first,accounts,x).Ticket);
        accounts.Revoke(first);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.Route(first,accounts,x));
        Assert.AreEqual("A",workflow.ClaimNext(second).Hold.ApplicantId);
    }
    [TestMethod] public void TwoReadyOfficersClaimInFifoOrder()
    {
        var x=Guid.NewGuid();var y=Guid.NewGuid();
        store.Route(first,accounts,x);store.Route(second,accounts,y);
        clock.Now=clock.Now.AddSeconds(3);
        Assert.IsNull(store.Route(second,accounts,y).Ticket);
        Assert.AreEqual("A",store.Route(first,accounts,x).Ticket!.Hold.ApplicantId);
        Assert.AreEqual("B",store.Route(second,accounts,y).Ticket!.Hold.ApplicantId);
        Assert.AreEqual(2,workflow.Load(first).Active.Length);
    }
    [TestCleanup] public void Cleanup(){SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    private ReviewTicket Claim(ClaimsPrincipal user)
    {
        var s=workflow.Load(user).Saved;var id=s.Workspace.Pending()[0];return workflow.Claim(user,s.Version,id,s.Workspace.Find(id)!.Revision);
    }
    [TestMethod] public void OnlyFifoHeadAndCurrentRevisionCanBeClaimed()
    {
        var v=workflow.Load(first).Saved.Version;
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Claim(first,v,"B",1));
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Claim(first,v,"A",2));
        Assert.AreEqual("A",Claim(first).Hold.ApplicantId);
    }
    [TestMethod] public async Task CompetingOfficersExactlyOneWins()
    {
        var v=workflow.Load(first).Saved.Version;
        bool Attempt(ClaimsPrincipal actor){try{workflow.Claim(actor,v,"A",1);return true;}catch(InvalidOperationException){return false;}}
        var outcomes=await Task.WhenAll(Task.Run(()=>Attempt(first)),Task.Run(()=>Attempt(second)));
        Assert.AreEqual(1,outcomes.Count(x=>x));
        Assert.AreEqual(1,workflow.Load(first).Activity.Count);
    }
    [TestMethod] public void OtherOfficerAndOtherTabCannotUseOrReleaseTicket()
    {
        var t=Claim(first);var sameAccount=accounts.SignIn("canbo","CanBo!Demo22")!;
        Assert.IsFalse(workflow.Load(second,t.Token).OwnsHold);
        Assert.IsFalse(workflow.Load(sameAccount,t.Token).OwnsHold);
        Assert.IsFalse(workflow.Load(first).OwnsHold);
        Assert.ThrowsException<InvalidOperationException>(()=>Claim(first));
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Release(second,t.Token));
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Renew(sameAccount,t.Token));
        Assert.IsTrue(workflow.Load(first,t.Token).OwnsHold);
    }
    [TestMethod] public void ReleaseAllowsHandoffWithoutChangingFifo()
    {
        var t=Claim(first);workflow.Release(first,t.Token);
        var next=Claim(second);Assert.AreNotEqual(t.Token,next.Token);
        CollectionAssert.AreEqual(new[]{"A","B"},workflow.Load(second).Saved.Workspace.Pending());
        Assert.AreEqual("canbo2",next.Hold.Officer);
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Release(first,t.Token));
    }
    [TestMethod] public void ExpiryAndRenewalRejectOldTicket()
    {
        var t=Claim(first);clock.Now=clock.Now.AddMinutes(4);
        var renewed=workflow.Renew(first,t.Token);Assert.IsTrue(renewed.Hold.Until>t.Hold.Until);
        clock.Now=clock.Now.AddMinutes(5);
        Assert.IsNull(workflow.Load(first,t.Token).Hold);
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Renew(first,t.Token));
        var next=Claim(second);Assert.AreNotEqual(t.Token,next.Token);
        Assert.IsTrue(workflow.Load(second,next.Token).Activity.Any(x=>x.Action.StartsWith("Hết hạn")));
    }
    [TestMethod] public void CompletionCommitsFifoReviewAndActorExactlyOnce()
    {
        var t=Claim(first);var v=workflow.Load(first).Saved.Version;
        var result=workflow.Complete(first,v,t.Token,"A",1,null,"Kiểm tra mẫu");
        Assert.AreEqual(FileStatus.Verified,result.Applicant.Status);
        var saved=workflow.Load(second);
        Assert.AreEqual(v+1,saved.Saved.Version);
        CollectionAssert.AreEqual(new[]{"B"},saved.Saved.Workspace.Pending());
        Assert.AreEqual(1,saved.Saved.Workspace.ReviewHistory("A").Count);
        Assert.IsNull(saved.Hold);
        Assert.AreEqual("canbo",saved.Activity[0].Officer);
        Assert.IsTrue(saved.Activity[0].Action.StartsWith("Ghi kết quả"));
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Complete(first,v,t.Token,"A",1,null,null));
        Assert.AreEqual(1,workflow.Load(second).Saved.Workspace.ReviewHistory().Count);
    }
    [TestMethod] public void StaleVersionOrWrongIdNeverCommitsReviewAndHoldRemains()
    {
        var t=Claim(first);var saved=store.LoadOrCreate();
        saved.Workspace.Add(new Applicant("C","Hồ sơ mẫu C","Nhóm A",8,8,8,true));var updated=store.Save(saved.Workspace,saved.Version);
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Complete(first,saved.Version,t.Token,"A",1,null,null));
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Complete(first,updated,t.Token,"B",1,null,null));
        var view=workflow.Load(first,t.Token);Assert.IsTrue(view.OwnsHold);
        Assert.AreEqual(0,view.Saved.Workspace.ReviewHistory().Count);
        Assert.AreEqual(1,view.Activity.Count);
    }
    [TestMethod] public void GeneralSaveCannotArchiveOrReviewHeldHead()
    {
        var t=Claim(first);var s=store.LoadOrCreate();s.Workspace.Archive("A");
        Assert.ThrowsException<InvalidOperationException>(()=>store.Save(s.Workspace,s.Version));
        s=store.LoadOrCreate();s.Workspace.ReviewNext();
        Assert.ThrowsException<InvalidOperationException>(()=>store.Save(s.Workspace,s.Version));
        Assert.IsTrue(workflow.Load(first,t.Token).OwnsHold);
        Assert.AreEqual(0,store.LoadOrCreate().Workspace.ReviewHistory().Count);
    }
    [TestMethod] public void LeasePersistsAcrossStoreReopenAndResetClearsIt()
    {
        var t=Claim(first);var reopened=new SqliteWorkspaceStore(Path.Combine(dir,"demo.sqlite3"),clock);
        var other=new StaffReviewWorkflow(reopened,accounts);Assert.IsTrue(other.Load(first,t.Token).OwnsHold);
        var s=reopened.LoadOrCreate();reopened.Save(new AdmissionWorkspace(),s.Version,true);
        var view=other.Load(first,t.Token);Assert.IsNull(view.Hold);Assert.AreEqual(0,view.Activity.Count);
    }
    [TestMethod] public void AnonymousCandidateAndRevokedStaffCannotOperate()
    {
        var candidate=accounts.OpenCandidateSession(new CandidateIdentity("WEB-TEST","0900000001"))!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>workflow.Load(candidate));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>workflow.Load(new ClaimsPrincipal(new ClaimsIdentity())));
        var t=Claim(first);accounts.Revoke(first);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>workflow.Release(first,t.Token));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>workflow.Renew(first,t.Token));
    }

    [TestMethod] public async Task ConcurrentAutomaticAssignmentsUseTwoUniqueCases()
    {
        var tickets=await Task.WhenAll(Task.Run(()=>workflow.ClaimNext(first)),Task.Run(()=>workflow.ClaimNext(second)));
        CollectionAssert.AreEquivalent(new[]{"A","B"},tickets.Select(x=>x.Hold.ApplicantId).ToArray());
        var current=workflow.Load(first,tickets[0].Token);
        Assert.AreEqual(2,current.Active.Length);
        Assert.IsTrue(current.OwnsHold);
        Assert.IsNull(current.NextId);
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.ClaimNext(first));
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Release(first,tickets[1].Token));
    }

    [TestMethod] public void SecondCanFinishFirstAndBothResultsSurvive()
    {
        var v=store.LoadOrCreate().Version;
        var a=workflow.ClaimNext(first);var b=workflow.ClaimNext(second);
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Complete(second,v,b.Token,"A",1,null,null));
        var later=workflow.Complete(second,v,b.Token,"B",1,null,"Xong trước");
        CollectionAssert.AreEqual(new[]{"A"},later.Saved.Workspace.Pending());
        var done=workflow.Complete(first,v,a.Token,"A",1,null,"Xong sau");
        Assert.AreEqual(v+2,done.Saved.Version);
        Assert.AreEqual(FileStatus.Verified,done.Saved.Workspace.Find("A")!.Status);
        Assert.AreEqual(FileStatus.NeedsCorrection,done.Saved.Workspace.Find("B")!.Status);
        CollectionAssert.AreEqual(new[]{"B","A"},done.Saved.Workspace.ReviewHistory().Select(x=>x.ApplicantId).ToArray());
        Assert.IsTrue(done.Saved.Workspace.CheckInvariant());
        Assert.AreEqual(0,workflow.Load(first).Active.Length);
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Complete(second,v,b.Token,"B",1,null,null));
    }

    [TestMethod] public void ExpiredFirstIsReassignedAndRenewedSecondIsProtected()
    {
        var a=workflow.ClaimNext(first);var b=workflow.ClaimNext(second);
        clock.Now=clock.Now.AddMinutes(4);
        workflow.Renew(second,b.Token);
        clock.Now=clock.Now.AddMinutes(1);
        Assert.AreEqual("A",workflow.Load(first).NextId);
        Assert.IsTrue(workflow.Load(second,b.Token).OwnsHold);
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        Assert.AreEqual("A",workflow.ClaimNext(admin).Hold.ApplicantId);
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.Release(first,a.Token));
        var saved=store.LoadOrCreate();saved.Workspace.Archive("B");
        Assert.ThrowsException<InvalidOperationException>(()=>store.Save(saved.Workspace,saved.Version));
    }

    [TestMethod] public void SameOfficerOnAnotherTabCannotTakeSecondCase()
    {
        var ticket=workflow.ClaimNext(first);
        var other=accounts.SignIn("canbo","CanBo!Demo22")!;
        Assert.ThrowsException<InvalidOperationException>(()=>workflow.ClaimNext(other));
        Assert.AreEqual("B",workflow.Load(second).NextId);
        workflow.Release(first,ticket.Token);
        Assert.AreEqual("A",workflow.ClaimNext(second).Hold.ApplicantId);
    }
}
