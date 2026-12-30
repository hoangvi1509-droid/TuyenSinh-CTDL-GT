using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using System.Security.Claims;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
[TestClass]
public class AuthorizationTests
{
    private string dir="";
    private DemoAccounts accounts=null!;
    private SqliteWorkspaceStore store=null!;
    private CandidateWorkspace portal=null!;
    private CandidateReceipt first=null!,second=null!;
    private string id1=>first.Identity.ApplicantId;
    private string id2=>second.Identity.ApplicantId;
    private void CreateReceipts(){first=store.CreateCandidateAccess("0900000001");second=store.CreateCandidateAccess("0900000002");}
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now {get;set;}=new(2026,1,1,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    [TestInitialize] public void Setup(){dir=Path.Combine(Path.GetTempPath(),"ts-v22-test-"+Guid.NewGuid().ToString("N"));accounts=new();store=new(Path.Combine(dir,"demo.sqlite3"));portal=new(store,accounts);CreateReceipts();}
    [TestCleanup] public void Cleanup(){SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    private ClaimsPrincipal One()=>accounts.OpenCandidateSession(store.ResolveCandidateAccess(first.AccessCode)!)!;
    private ClaimsPrincipal Two()=>accounts.OpenCandidateSession(store.ResolveCandidateAccess(second.AccessCode)!)!;
    private ClaimsPrincipal Staff()=>accounts.SignIn("canbo","CanBo!Demo22")!;
    private ClaimsPrincipal Admin()=>accounts.SignIn("admin","QuanTri!Demo22")!;
    private static Applicant Form(string id,string phone){var f=Exam2026.Sample();f.Identity="CC-MAU-"+id;var y=f.Years[2];return new(id,"Thí sinh giả lập", "Nhóm A",y.Marks[0]??0,y.Marks[1]??0,y.Marks[2]??0,false,Registration:new("2008-01-01",y.School,phone,RegistrationRules.NoPriority,f));}
    private static DemoPhoneVerification Otp(string id,string phone){var otp=new DemoPhoneVerification();string c=otp.Issue("Demo@12345",id,phone);Assert.IsTrue(otp.Confirm(c,id,phone));return otp;}
    private long Empty(){var saved=store.LoadOrCreate();long v=store.Save(new AdmissionWorkspace(),saved.Version,true);CreateReceipts();return v;}
    private static AdmissionPlan SelectionPlan()=>new(0,new(18.25m,5.5m),false,[new("AT","An toàn mẫu",1,18.75m),new("KT","Kỹ thuật mẫu",1,19)]);
    private (ClaimsPrincipal A,ClaimsPrincipal B,ClaimsPrincipal Admin,long Run) ReadyToPublish()
    {
        var version=Empty();var a=One();var b=Two();var admin=Admin();
        var ws=new AdmissionWorkspace();
        ws.Add(new Applicant(id1,"Nguyễn Thí Sinh","Nhóm A",9,9,9,true));
        ws.Add(new Applicant(id2,"Trần Dự Bị","Nhóm A",8,8,8,true));
        ws.ReviewNext();ws.ReviewNext();
        store.Save(ws,version);
        var plan=store.SavePlan(admin,accounts,SelectionPlan());
        store.SaveChoices(a,accounts,plan.Version,1,0,["AT"]);
        store.SaveChoices(b,accounts,plan.Version,1,0,["AT"]);
        plan=store.SavePlan(admin,accounts,plan with {Locked=true});
        var run=store.SimulateSelection(admin,accounts,plan.Version);
        Assert.AreEqual(1,run.Result.Placed);
        return (a,b,admin,store.SaveRound(admin,accounts,run));
    }

    [TestMethod] public void RoundApprovalAndPublicationAreSeparateAndBoundToIntake()
    {
        var (a,b,admin,id)=ReadyToPublish();
        var staff=Staff();
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.RoundHistory(a,accounts));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.LoadRound(a,accounts,id));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.AdvanceRound(staff,accounts,id,false));
        Assert.ThrowsException<InvalidOperationException>(()=>store.AdvanceRound(admin,accounts,id,true));
        store.AdvanceRound(admin,accounts,id,false);
        Assert.IsNull(store.MyDecision(a,accounts));
        Assert.AreEqual(1,store.RoundHistory(staff,accounts).Runs.Single().Stage);
        store.AdvanceRound(admin,accounts,id,true);
        Assert.AreEqual(id1,store.MyDecision(a,accounts)!.Original.Id);
        Assert.AreEqual(SeatState.Waiting,store.MyDecision(b,accounts)!.State);
        Assert.ThrowsException<InvalidOperationException>(()=>store.AdvanceRound(admin,accounts,id,true));
        Assert.ThrowsException<InvalidOperationException>(()=>store.SavePlan(admin,accounts,store.StaffPlan(admin,accounts)));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.OfferVacancies(staff,accounts,id));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.MyDecision(staff,accounts));
        var other=store.SaveIntake(store.CurrentIntake() with {Id=-1,Name="Đợt kiểm tra",Revision=0},"admin");
        var sibling=store.ForIntake(other.Id);
        var peer=accounts.SignIn("admin","QuanTri!Demo22",other.Id)!;
        Assert.AreEqual(0,sibling.RoundHistory(peer,accounts).Runs.Length);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.AdvanceRound(peer,accounts,id,true));
    }

    [TestMethod] public void WithdrawalFillsExactlyOneVacancyAndCannotBeReplayed()
    {
        var (a,b,admin,id)=ReadyToPublish();
        store.AdvanceRound(admin,accounts,id,false);
        store.AdvanceRound(admin,accounts,id,true);
        Assert.AreEqual(0,store.OfferVacancies(admin,accounts,id));
        Assert.ThrowsException<InvalidOperationException>(()=>store.ReplyToSeat(b,accounts,id,0,true));
        store.ReplyToSeat(a,accounts,id,1,false);
        Assert.ThrowsException<InvalidOperationException>(()=>store.ReplyToSeat(a,accounts,id,1,true));
        Assert.AreEqual(1,store.OfferVacancies(admin,accounts,id));
        Assert.AreEqual(0,store.OfferVacancies(admin,accounts,id));
        var extra=store.MyDecision(b,accounts)!;
        Assert.AreEqual(2,extra.Round);Assert.AreEqual("AT",extra.Track);
        Assert.ThrowsException<InvalidOperationException>(()=>store.ReplyToSeat(b,accounts,id,1,false));
        store.ReplyToSeat(b,accounts,id,2,true);
        Assert.AreEqual(SeatState.Accepted,store.MyDecision(b,accounts)!.State);
        Assert.AreEqual(SeatState.Declined,store.MyDecision(a,accounts)!.State);
        Assert.AreEqual("AT",store.LoadRound(admin,accounts,id).Result.Rows.Single(x=>x.Id==id1).Track);
        Assert.IsNull(store.LoadRound(admin,accounts,id).Result.Rows.Single(x=>x.Id==id2).Track);
        var current=store.LoadOrCreate();Assert.IsTrue(current.Workspace.CheckInvariant());
        store.Save(new AdmissionWorkspace(),current.Version,true);
        var clean=store.RoundHistory(admin,accounts);
        Assert.AreEqual(0,clean.Decisions.Length);Assert.AreEqual(0,clean.Runs.Length);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.MyDecision(b,accounts));
    }

    [TestMethod] public void CannotPublishAnOutdatedOrModifiedRun()
    {
        var (a,b,admin,id)=ReadyToPublish();
        var run=store.LoadRound(admin,accounts,id);
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveRound(admin,accounts,run with {Result=run.Result with {Placed=0}}));
        store.AdvanceRound(admin,accounts,id,false);
        var ws=store.LoadOrCreate();store.Save(ws.Workspace,ws.Version);
        Assert.ThrowsException<InvalidOperationException>(()=>store.AdvanceRound(admin,accounts,id,true));
        Assert.IsNull(store.MyDecision(b,accounts));
        var plan=store.SavePlan(admin,accounts,run.Plan with {Locked=false});
        var opened=store.SimulateSelection(admin,accounts,plan.Version);
        var openId=store.SaveRound(admin,accounts,opened);
        Assert.ThrowsException<InvalidOperationException>(()=>store.AdvanceRound(admin,accounts,openId,false));
        store.SaveChoices(a,accounts,plan.Version,1,1,["KT"]);
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveRound(admin,accounts,opened));
    }

    [TestMethod] public void ConcurrentCandidateRepliesCommitOnlyOneAnswer()
    {
        var (a,_,admin,id)=ReadyToPublish();
        store.AdvanceRound(admin,accounts,id,false);store.AdvanceRound(admin,accounts,id,true);
        int writes=0;
        Parallel.ForEach(new[]{true,false},accept=>{
            try{store.ReplyToSeat(a,accounts,id,1,accept);Interlocked.Increment(ref writes);}
            catch(InvalidOperationException){}
        });
        Assert.AreEqual(1,writes);
        Assert.IsTrue(store.MyDecision(a,accounts)!.State is SeatState.Accepted or SeatState.Declined);
    }
    [TestMethod] public void SelectionRequiresCorrectRoleSessionAndIntake()
    {
        Empty();
        var staff=Staff();var admin=Admin();var one=One();
        var other=accounts.SignIn("admin","QuanTri!Demo22",1)!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.SavePlan(staff,accounts,SelectionPlan()));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.SavePlan(other,accounts,SelectionPlan()));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.StaffPlan(one,accounts));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.SimulateSelection(one,accounts,1));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.MyChoices(admin,accounts));
        Assert.ThrowsException<InvalidOperationException>(()=>store.MyChoices(one,accounts));
        Assert.ThrowsException<InvalidOperationException>(()=>store.SimulateSelection(staff,accounts,0));
        var saved=store.SavePlan(admin,accounts,SelectionPlan());
        Assert.AreEqual(18.75m,store.StaffPlan(staff,accounts).Tracks[0].Floor);
        Assert.ThrowsException<InvalidOperationException>(()=>store.SavePlan(admin,accounts,SelectionPlan()));
        Assert.ThrowsException<InvalidOperationException>(()=>store.SavePlan(admin,accounts,saved with {Tracks=[saved.Tracks[0]]}));
        accounts.Revoke(staff);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.SimulateSelection(staff,accounts,saved.Version));
    }
    [TestMethod] public void ChoicesArePersonalVersionedAndDoNotMutateQueue()
    {
        long v=Empty();
        var one=One();var two=Two();
        var firstSave=portal.Submit(one,v,Form(id1,first.Identity.Phone),Otp(id1,first.Identity.Phone));
        var saved=portal.Submit(two,firstSave.Version,Form(id2,second.Identity.Phone),Otp(id2,second.Identity.Phone));
        var plan=store.SavePlan(Admin(),accounts,SelectionPlan());
        var before=store.MyChoices(one,accounts);
        Assert.IsTrue(before.CanEdit);
        Assert.ThrowsException<ArgumentException>(()=>store.SaveChoices(one,accounts,plan.Version,before.Revision,0,["AT","AT"]));
        var choices=store.SaveChoices(one,accounts,plan.Version,before.Revision,0,["KT","AT"]);
        Assert.AreEqual(1L,choices.Choices.Version);
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveChoices(one,accounts,plan.Version,before.Revision,0,["AT"]));
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveChoices(one,accounts,plan.Version,before.Revision+1,1,["AT"]));
        Assert.AreEqual(0,store.MyChoices(two,accounts).Choices.Codes.Length);
        var run=store.SimulateSelection(Staff(),accounts,plan.Version);
        Assert.AreEqual(saved.Version,run.StoreVersion);
        Assert.AreEqual(0,run.Result.Placed);
        CollectionAssert.AreEqual(new[]{"KT","AT"},run.Result.Rows.Single(x=>x.Id==id1).Choices);
        Assert.AreEqual(saved.Version,store.LoadOrCreate().Version);
        Assert.IsTrue(store.LoadOrCreate().Workspace.CheckInvariant());
        store.SaveChoices(one,accounts,plan.Version,before.Revision,1,[]);
        Assert.AreEqual(0,store.MyChoices(one,accounts).Choices.Codes.Length);
    }
    [TestMethod] public void SelectionPlansAreIsolatedAndResetOnlyClearsChoices()
    {
        long v=Empty();var one=One();var admin=Admin();
        var submitted=portal.Submit(one,v,Form(id1,first.Identity.Phone),Otp(id1,first.Identity.Phone));
        var plan=store.SavePlan(admin,accounts,SelectionPlan());
        var rev=store.MyChoices(one,accounts).Revision;
        store.SaveChoices(one,accounts,plan.Version,rev,0,["AT"]);
        var other=store.SaveIntake(store.CurrentIntake() with {Id=-1,Name="Đợt thử riêng",Revision=0},"admin");
        var sibling=store.ForIntake(other.Id);
        var otherAdmin=accounts.SignIn("admin","QuanTri!Demo22",other.Id)!;
        Assert.AreEqual(0L,sibling.StaffPlan(otherAdmin,accounts).Version);
        sibling.SavePlan(otherAdmin,accounts,SelectionPlan() with {Locked=true});
        Assert.IsFalse(store.StaffPlan(admin,accounts).Locked);
        store.Save(new AdmissionWorkspace(),submitted.Version,true);
        Assert.AreEqual(plan.Version,store.StaffPlan(admin,accounts).Version);
        Assert.IsTrue(sibling.StaffPlan(otherAdmin,accounts).Locked);
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(dir,"demo.sqlite3"),Mode=SqliteOpenMode.ReadOnly}.ToString());
        db.Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT COUNT(*) FROM selection_choices";
        Assert.AreEqual(0L,Convert.ToInt64(cmd.ExecuteScalar()));
    }
    [TestMethod] public void ConfigurationAndIntakeLocksBlockStaleWrites()
    {
        long v=Empty();var one=One();var admin=Admin();
        portal.Submit(one,v,Form(id1,first.Identity.Phone),Otp(id1,first.Identity.Phone));
        var plan=store.SavePlan(admin,accounts,SelectionPlan());
        var rev=store.MyChoices(one,accounts).Revision;
        store.SaveChoices(one,accounts,plan.Version,rev,0,["AT"]);
        var locked=store.SavePlan(admin,accounts,plan with {Locked=true});
        Assert.ThrowsException<InvalidOperationException>(()=>store.SimulateSelection(admin,accounts,plan.Version));
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveChoices(one,accounts,plan.Version,rev,1,[]));
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveChoices(one,accounts,locked.Version,rev,1,[]));
        var open=store.SavePlan(admin,accounts,locked with {Locked=false});
        store.SaveIntake(store.CurrentIntake() with {Enabled=false},"admin");
        Assert.ThrowsException<InvalidOperationException>(()=>store.SaveChoices(one,accounts,open.Version,rev,1,[]));
        Assert.AreEqual("AT",store.MyChoices(one,accounts).Choices.Codes.Single());
    }
    [TestMethod] public void NoticeOnlyAfterCommitAndNotOnIdempotentReplay()
    {
        long v=Empty();
        var one=One();var staff=Staff();
        using var listener=store.SubscribeNotices(staff,accounts);
        var request=Guid.NewGuid();
        var form=Form(id1,first.Identity.Phone);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(one,v,form,new(),requestId:request,firstSubmission:true));
        Assert.IsFalse(listener.Changes.TryRead(out _));
        var saved=portal.Submit(one,v,form,Otp(id1,first.Identity.Phone),requestId:request,firstSubmission:true);
        Assert.IsTrue(listener.Changes.TryRead(out _));
        var replay=portal.Submit(one,v,form,new(),requestId:request,firstSubmission:true);
        Assert.AreEqual(saved.Receipt,replay.Receipt);
        Assert.IsFalse(listener.Changes.TryRead(out _));
        var message=store.ReadNotices(staff,accounts).Items.Single();
        Assert.AreEqual("Phiếu mới · "+id1,message.Text);
        Assert.IsFalse(message.Text.Contains(first.Identity.Phone));
    }
    [TestMethod] public void CandidateGetsOwnPublishedResultButNoClaimOrStaffNote()
    {
        long v=Empty();
        var one=One();var two=Two();var staff=Staff();
        using var own=store.SubscribeNotices(one,accounts);
        using var other=store.SubscribeNotices(two,accounts);
        var saved=portal.Submit(one,v,Form(id1,first.Identity.Phone),Otp(id1,first.Identity.Phone));
        var flow=new StaffReviewWorkflow(store,accounts);
        var hold=flow.ClaimNext(staff);
        Assert.IsFalse(own.Changes.TryRead(out _));
        Assert.AreEqual(0,store.ReadNotices(one,accounts).Items.Count);
        var done=flow.Complete(staff,saved.Version,hold.Token,id1,1,new ReviewDocuments(null,null),"Ghi chú riêng");
        Assert.IsTrue(own.Changes.TryRead(out _));
        Assert.IsFalse(other.Changes.TryRead(out _));
        var row=store.ReadNotices(one,accounts).Items.Single();
        StringAssert.Contains(row.Text,"Cần bổ sung");
        Assert.IsFalse(row.Text.Contains("Ghi chú riêng")||row.Text.Contains("canbo")||row.Text.Contains(id1));
        Assert.AreEqual(0,store.ReadNotices(two,accounts).Items.Count);
        portal.Supplement(one,done.Saved.Version,"Bổ sung mẫu");
        var list=store.ReadNotices(staff,accounts);
        Assert.AreEqual(2,list.Items.Count);
        Assert.AreEqual("Bổ sung chứng từ · "+id1,list.Items[0].Text);
    }
    [TestMethod] public void NoticeReadMarkerIsSessionScopedAndDoesNotSwallowNewerReceipts()
    {
        var v=Empty();var staff=Staff();var another=Staff();
        using var listener=store.SubscribeNotices(staff,accounts);
        var firstSave=portal.Submit(One(),v,Form(id1,first.Identity.Phone),Otp(id1,first.Identity.Phone));
        var shown=store.ReadNotices(staff,accounts);
        portal.Submit(Two(),firstSave.Version,Form(id2,second.Identity.Phone),Otp(id2,second.Identity.Phone));
        Assert.IsTrue(listener.Changes.TryRead(out _));
        Assert.IsFalse(listener.Changes.TryRead(out _));
        store.MarkNoticesRead(staff,accounts,shown);
        var latest=store.ReadNotices(staff,accounts);
        Assert.AreEqual(1,latest.Unread);
        Assert.AreEqual("Phiếu mới · "+id2,latest.Items[0].Text);
        Assert.AreEqual(2,store.ReadNotices(another,accounts).Unread);
        store.MarkNoticesRead(staff,accounts,latest);
        store.MarkNoticesRead(staff,accounts,shown);
        Assert.AreEqual(0,store.ReadNotices(staff,accounts).Unread);
    }
    [TestMethod] public void NoticeAccessEndsWithSessionOrGrantAndCannotCrossIntakes()
    {
        var other=accounts.SignIn("admin","QuanTri!Demo22",1)!;
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.ReadNotices(other,accounts));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.SubscribeNotices(other,accounts));
        var actor=Staff();accounts.Revoke(actor);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.ReadNotices(actor,accounts));
        var one=One();
        using var channel=store.SubscribeNotices(one,accounts);
        store.Save(new AdmissionWorkspace(),store.LoadOrCreate().Version,true);
        Assert.IsTrue(channel.Changes.TryRead(out _));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>store.ReadNotices(one,accounts));
    }
    [TestMethod] public void IntakeWakeupsAreIsolatedAndDisposalStopsDelivery()
    {
        var hub=new NoticeHub();
        using var a=hub.Listen(1,"same",Guid.NewGuid());
        using var b=hub.Listen(2,"same",Guid.NewGuid());
        using var desk=hub.Listen(1,null,Guid.NewGuid());
        hub.Changed(1,"same");
        Assert.IsTrue(a.Changes.TryRead(out _));
        Assert.IsFalse(b.Changes.TryRead(out _));Assert.IsFalse(desk.Changes.TryRead(out _));
        a.Dispose();hub.Changed(1,"same");
        Assert.IsFalse(a.Changes.TryRead(out _));
        Assert.IsTrue(a.Changes.Completion.IsCompleted);
    }
    [TestMethod] public void LoginRejectsWrongOrUnknownCredentials(){Assert.IsNull(accounts.SignIn("thisinh01","wrong"));Assert.IsNull(accounts.SignIn("thisinh01","ThiSinh01!Demo"));Assert.IsNull(accounts.SignIn("thisinh02","ThiSinh02!Demo"));Assert.IsNull(accounts.SignIn("nobody","ThiSinh01!Demo"));Assert.IsTrue(accounts.IsActive(One()));}
    [TestMethod] public void RolesAndAdministrativePermissionsAreDistinct(){var candidate=One();var staff=Staff();var admin=Admin();Assert.AreEqual(id1,accounts.RequireCandidate(candidate).ApplicantId);Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireStaff(candidate));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireCandidate(staff));accounts.RequireStaff(staff);accounts.RequireStaff(admin);Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireAdmin(staff));accounts.RequireAdmin(admin);}
    [TestMethod] public void AnonymousAndForgedPrincipalCannotPass(){var anonymous=new ClaimsPrincipal(new ClaimsIdentity());var fake=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"admin"),new Claim(ClaimTypes.Role,AdmissionRoles.Admin),new Claim(AdmissionRoles.SessionClaim,"fake")},"fake"));Assert.IsFalse(accounts.IsActive(anonymous));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireAdmin(fake));Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Load(anonymous));}
    [TestMethod] public void LogoutRevokesServerSession(){var candidate=One();var other=One();accounts.Revoke(candidate);Assert.IsFalse(accounts.IsActive(candidate));Assert.IsTrue(accounts.IsActive(other));Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Load(candidate));}
    [TestMethod] public void SessionExpiresWithoutSliding(){var clock=new Clock();var local=new DemoAccounts(clock);var user=local.SignIn("canbo","CanBo!Demo22")!;clock.Now=clock.Now.AddMinutes(29);local.RequireStaff(user);clock.Now=clock.Now.AddMinutes(1);Assert.IsFalse(local.IsActive(user));Assert.ThrowsException<UnauthorizedAccessException>(()=>local.RequireStaff(user));}
    [TestMethod] public void CandidateCannotSubmitForOtherAccountOrPhone(){long v=Empty();var user=One();Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Submit(user,v,Form(id2,"0900000002"),Otp(id2,"0900000002")));Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Submit(user,v,Form(id1,"0900000002"),Otp(id1,"0900000002")));Assert.AreEqual(0,store.LoadOrCreate().Workspace.All().Count);}
    [TestMethod] public void CandidateProjectionContainsOnlyOwnApplicantAndHistory(){long v=Empty();var one=One();var two=Two();var a=portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"));var b=portal.Submit(two,a.Version,Form(id2,"0900000002"),Otp(id2,"0900000002"));Assert.AreEqual(id2,b.Applicant!.Id);Assert.AreEqual(2,b.QueuePosition!.Value);Assert.IsTrue(b.Timeline.All(x=>x.Id==id2));var first=portal.Load(one);Assert.AreEqual(id1,first.Applicant!.Id);Assert.AreEqual(1,first.QueuePosition!.Value);Assert.IsTrue(first.Timeline.All(x=>x.Id==id1));}
    [TestMethod] public void CandidateRequiresOtpAndCannotEditPending(){long v=Empty();var one=One();Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(one,v,Form(id1,"0900000001"),new()));var a=portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"));Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(one,a.Version,Form(id1,"0900000001"),Otp(id1,"0900000001")));Assert.AreEqual(1,portal.Load(one).Applicant!.Revision);}
    [TestMethod] public void CandidateCorrectionPreservesHistoryAndRejectsStaleWrite(){long v=Empty();var one=One();var two=Two();var a=portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"));var b=portal.Submit(two,a.Version,Form(id2,"0900000002"),Otp(id2,"0900000002"));var saved=store.LoadOrCreate();saved.Workspace.ReviewNext(new ReviewDocuments(null,null),"Thiếu học bạ");long next=store.Save(saved.Workspace,saved.Version);Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(one,b.Version,"Bổ sung mẫu"));var updated=portal.Submit(one,next,Form(id1,"0900000001"),Otp(id1,"0900000001"));Assert.AreEqual(2,updated.Applicant!.Revision);Assert.AreEqual(1,updated.Rounds.Count);CollectionAssert.AreEqual(new[]{id2,id1},store.LoadOrCreate().Workspace.Pending());}
    [TestMethod] public void CandidateDocumentAuthorizationDeniesCrossAccountAndOcr(){var one=One();var two=Two();accounts.RequireDocument(one,id1);Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireDocument(one,id2));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireDocument(two,id1));Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireDocument(one,id1,staffOnly:true));accounts.RequireDocument(Staff(),id1,staffOnly:true);accounts.RequireDocument(Admin(),id2);}
    [TestMethod] public void CandidateCannotSupplementOtherApplicantOrBypassPending(){long v=Empty();var one=One();var two=Two();var a=portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"));Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(two,a.Version,"Bổ sung mẫu"));Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(one,a.Version,"Bổ sung mẫu"));Assert.AreEqual(FileStatus.Pending,portal.Load(one).Applicant!.Status);}
    [TestMethod] public void ReceiptIsRandomAndPrivateHashPersistsAcrossRestart()
    {
        Assert.AreNotEqual(id1,id2);
        Assert.AreNotEqual(first.AccessCode,second.AccessCode);
        Assert.AreEqual(32,first.AccessCode.Length);
        Assert.IsTrue(AdmissionRoles.IsReservedId(id1));
        string path=Path.Combine(dir,"demo.sqlite3");
        using(var c=new SqliteConnection("Data Source="+path))
        {
            c.Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT receipt_hash FROM candidate_access WHERE applicant_id=$id";cmd.Parameters.AddWithValue("$id",id1);
            string hash=(string)cmd.ExecuteScalar()!;Assert.AreEqual(64,hash.Length);Assert.AreNotEqual(first.AccessCode,hash);
            Assert.AreEqual(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(first.AccessCode))),hash);
        }
        var reopened=new SqliteWorkspaceStore(path);
        Assert.AreEqual(first.Identity,reopened.ResolveCandidateAccess(first.AccessCode));
        Assert.IsFalse(reopened.LoadOrCreate().Workspace.SnapshotJson().Contains(first.AccessCode));
    }
    [TestMethod] public void VisibleIdAndUnknownReceiptCannotOpenCandidateAccess()
    {
        Assert.IsNull(store.ResolveCandidateAccess(id1));
        Assert.IsNull(store.ResolveCandidateAccess(new string('0',32)));
        Assert.IsNull(store.ResolveCandidateAccess(first.AccessCode+"0"));
        Assert.ThrowsException<ArgumentException>(()=>store.CreateCandidateAccess("0123456789"));
    }
    [TestMethod] public void ResetRevokesReceiptsAndExistingCandidateCannotSubmit()
    {
        var user=One();var old=first;long current=store.LoadOrCreate().Version;
        long version=store.Save(new AdmissionWorkspace(),current,true);
        Assert.IsNull(store.ResolveCandidateAccess(old.AccessCode));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Load(user));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Submit(user,version,Form(old.Identity.ApplicantId,old.Identity.Phone),Otp(old.Identity.ApplicantId,old.Identity.Phone)));
    }
    [TestMethod] public void ReceiptReopensOnlyOwnedApplicantAfterProcessSessionRestart()
    {
        long v=Empty();var a=portal.Submit(One(),v,Form(id1,"0900000001"),Otp(id1,"0900000001"));
        var newAccounts=new DemoAccounts();var reopened=new SqliteWorkspaceStore(Path.Combine(dir,"demo.sqlite3"));
        var resumed=newAccounts.OpenCandidateSession(reopened.ResolveCandidateAccess(first.AccessCode)!)!;
        Assert.AreEqual(id1,new CandidateWorkspace(reopened,newAccounts).Load(resumed).Applicant!.Id);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>newAccounts.RequireDocument(resumed,id2));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>newAccounts.RequireStaff(resumed));
    }

    private static CandidateDraft Draft(string name="Tên mẫu",int step=2)
        =>new(name,"2008-01-01","Nhóm A",RegistrationRules.NoPriority,Exam2026.Sample(),step);

    [TestMethod] public void DraftSurvivesStoreReopenAndIsIsolated()
    {
        long v=Empty();var one=One();var two=Two();
        var saved=portal.SaveDraft(one,0,Draft(),null);
        var reopened=new SqliteWorkspaceStore(Path.Combine(dir,"demo.sqlite3"));
        var freshAccounts=new DemoAccounts();
        var freshPortal=new CandidateWorkspace(reopened,freshAccounts);
        var renewed=freshAccounts.OpenCandidateSession(reopened.ResolveCandidateAccess(first.AccessCode)!)!;
        var restored=freshPortal.LoadDraft(renewed)!;
        Assert.AreEqual(saved.Tag,restored.Tag);Assert.AreEqual("Tên mẫu",restored.Data.Name);
        Assert.AreEqual(2,restored.Data.Step);Assert.AreEqual(8.4m,restored.Data.Exam.Years[2].Marks[0]!.Value);
        Assert.IsNull(portal.LoadDraft(two));Assert.AreEqual(v,reopened.LoadOrCreate().Version);
        Assert.AreEqual(0,reopened.LoadOrCreate().Workspace.Pending().Length);
    }

    [TestMethod] public void DraftStaleTabCannotOverwriteDeleteOrSubmit()
    {
        long v=Empty();var one=One();var otherTab=One();
        var firstSave=portal.SaveDraft(one,0,Draft(),null);
        var latest=portal.SaveDraft(otherTab,0,Draft("Bản mới"),firstSave.Tag);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.SaveDraft(one,0,Draft("Bản cũ"),firstSave.Tag));
        Assert.ThrowsException<InvalidOperationException>(()=>portal.DeleteDraft(one,firstSave.Tag));
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"),firstSave.Tag));
        Assert.AreEqual(latest.Tag,portal.LoadDraft(one)!.Tag);
        Assert.AreEqual(0,store.LoadOrCreate().Workspace.Pending().Length);
    }

    [TestMethod] public void SubmittingDraftRequiresOtpAndAtomicallyRemovesDraft()
    {
        long v=Empty();var one=One();var draft=portal.SaveDraft(one,0,Draft(),null);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Submit(one,v,Form(id1,"0900000001"),new(),draft.Tag));
        Assert.AreEqual(draft.Tag,portal.LoadDraft(one)!.Tag);
        var submitted=portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"),draft.Tag);
        Assert.IsNull(portal.LoadDraft(one));Assert.AreEqual(FileStatus.Pending,submitted.Applicant!.Status);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.SaveDraft(one,0,Draft(),null));
        CollectionAssert.AreEqual(new[]{id1},store.LoadOrCreate().Workspace.Pending());
    }

    [TestMethod] public void DraftDeleteAndResetRespectGrantAndOtherCandidates()
    {
        long v=Empty();var one=One();var two=Two();
        var a=portal.SaveDraft(one,0,Draft(),null);var b=portal.SaveDraft(two,0,Draft(),null);
        portal.DeleteDraft(one,a.Tag);Assert.IsNull(portal.LoadDraft(one));Assert.AreEqual(b.Tag,portal.LoadDraft(two)!.Tag);
        store.Save(new AdmissionWorkspace(),v,true);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.LoadDraft(two));
        using var c=new SqliteConnection("Data Source="+Path.Combine(dir,"demo.sqlite3"));c.Open();
        using var cmd=c.CreateCommand();cmd.CommandText="SELECT count(*) FROM candidate_drafts";
        Assert.AreEqual(0L,(long)cmd.ExecuteScalar()!);
    }

    [TestMethod] public void ExpiredDraftIsPurgedAndStaleTagRejected()
    {
        Empty();var one=One();var saved=portal.SaveDraft(one,0,Draft(),null);
        using(var c=new SqliteConnection("Data Source="+Path.Combine(dir,"demo.sqlite3")))
        {
            c.Open();using var cmd=c.CreateCommand();cmd.CommandText="UPDATE candidate_drafts SET expires_utc='2000-01-01T00:00:00.0000000+00:00'";
            cmd.ExecuteNonQuery();
        }
        Assert.IsNull(portal.LoadDraft(one));
        Assert.ThrowsException<InvalidOperationException>(()=>portal.SaveDraft(one,0,Draft(),saved.Tag));
        Assert.IsNotNull(portal.SaveDraft(one,0,Draft(),null));
    }

    [TestMethod] public void DraftMustBeDemoBoundedAndCandidateAuthorized()
    {
        Empty();var one=One();var bad=Draft();bad.Exam.Identity="012345678901";
        Assert.ThrowsException<ArgumentException>(()=>portal.SaveDraft(one,0,bad,null));
        var huge=Draft();huge.Exam.Residence=new string('x',70000);
        Assert.ThrowsException<ArgumentException>(()=>portal.SaveDraft(one,0,huge,null));
        Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.SaveDraft(Staff(),0,Draft(),null));
        accounts.Revoke(one);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.SaveDraft(one,0,Draft(),null));
    }

    [TestMethod] public void CorrectionDraftRequiresCurrentRevisionAndBlocksOtherTabSupplement()
    {
        long v=Empty();var one=One();
        portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"));
        var ws=store.LoadOrCreate();ws.Workspace.ReviewNext(new ReviewDocuments(null,null));v=store.Save(ws.Workspace,ws.Version);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.SaveDraft(one,0,Draft(),null));
        var d=portal.SaveDraft(one,1,Draft(),null);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(one,v,"Bổ sung mẫu"));
        Assert.AreEqual(d.Tag,portal.LoadDraft(one)!.Tag);
        var corrected=portal.Submit(one,v,Form(id1,"0900000001"),Otp(id1,"0900000001"),d.Tag);
        Assert.AreEqual(2,corrected.Applicant!.Revision);Assert.IsNull(portal.LoadDraft(one));
    }
}
