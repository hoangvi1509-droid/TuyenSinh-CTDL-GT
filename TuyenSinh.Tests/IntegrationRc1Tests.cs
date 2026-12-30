using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class IntegrationRc1Tests
{
    private string dir = "";
    private SqliteWorkspaceStore store = null!;
    private DemoAccounts accounts = null!;
    private CandidateWorkspace portal = null!;
    private CandidateReceipt first=null!,second=null!;
    private string id1=>first.Identity.ApplicantId;
    private string id2=>second.Identity.ApplicantId;
    private System.Security.Claims.ClaimsPrincipal One()=>accounts.OpenCandidateSession(store.ResolveCandidateAccess(first.AccessCode)!)!;
    private System.Security.Claims.ClaimsPrincipal Two()=>accounts.OpenCandidateSession(store.ResolveCandidateAccess(second.AccessCode)!)!;
    [TestInitialize] public void Setup()
    {
        dir = Path.Combine(Path.GetTempPath(), "ts-rc1-" + Guid.NewGuid().ToString("N"));
        store = new(Path.Combine(dir,"test.sqlite3"));
        accounts = new(); portal = new(store,accounts);
    }
    [TestCleanup] public void Cleanup(){SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    private long Empty(){var s=store.LoadOrCreate();long v=store.Save(new AdmissionWorkspace(),s.Version,true);first=store.CreateCandidateAccess("0900000001");second=store.CreateCandidateAccess("0900000002");return v;}
    private static Applicant Form(string id,string phone,bool incomplete=false)
    {
        var f=Exam2026.Sample();f.Identity="CC-MAU-"+id;f.LanguageCertificate="IELTS";f.IeltsBand=6.5m;
        var y=f.Years[2];if(incomplete){y.Period=SchoolYear.FirstSemester;y.Academic=y.Conduct="";y.Term1Marks[0]=8.4m;Array.Clear(y.Marks,0,y.Marks.Length);}
        return new(id,"Thí sinh mẫu", "Nhóm A",y.Marks[0]??0,y.Marks[1]??0,y.Marks[2]??0,false,
            Registration:new("2008-01-01",y.School,phone,RegistrationRules.FamilyPriority,f));
    }
    private static DemoPhoneVerification Otp(Applicant a)
    {var v=new DemoPhoneVerification();var phone=a.Registration!.Phone;Assert.IsTrue(v.Confirm(v.Issue("Demo@12345",a.Id,phone),a.Id,phone));return v;}
    private static ReviewDocuments Evidence(Applicant a)
    {
        var d=a.Registration!;var f=d.Form2026!;
        var e=new ExtendedEvidence{TranscriptName=a.Name,TranscriptBirth=d.BirthDate,TranscriptSex=f.Sex,TranscriptBirthplace=f.Birthplace,TranscriptEthnicity=f.Ethnicity,Years=f.Copy().Years,HasFamilyCertificate=true,HasMeritCertificate=true,FamilyMartyr="Người ghi công mẫu",MeritMartyr="Người ghi công mẫu",FamilyReference="BANG-MAU",MeritReference="BANG-MAU",RelationshipReviewed=true,HasIelts=true,IeltsName="THI SINH MAU",IeltsBirth=d.BirthDate,IeltsIdentity=f.Identity,IeltsBand=f.IeltsBand,IeltsTrf="TRF-MAU"};
        e.Relatives.Add(new(){Name=a.Name,Birth="2008",Relationship="Con (mẫu)"});
        return new(new(a.Id,a.Name,d.BirthDate,d.School,a.Score1,a.Score2,a.Score3),null,e);
    }
    [TestMethod] public void TwoCandidatesCorrectionThenRecheckAndRestart()
    {
        long v=Empty();var one=One();var two=Two();
        var a=Form(id1,"0900000001");var b=Form(id2,"0900000002");
        var first=portal.Submit(one,v,a,Otp(a));var second=portal.Submit(two,first.Version,b,Otp(b));
        var loaded=store.LoadOrCreate();var wrong=Evidence(a);wrong.Extended!.Years[0].Marks[0]=1;wrong.Extended.IeltsBand=7;
        Assert.AreEqual(FileStatus.NeedsCorrection,loaded.Workspace.ReviewNext(wrong).Status);v=store.Save(loaded.Workspace,loaded.Version);
        Assert.AreEqual(FileStatus.NeedsCorrection,portal.Load(one).Applicant!.Status);
        Assert.ThrowsException<InvalidOperationException>(()=>portal.Supplement(one,second.Version,"Bổ sung mẫu"));
        var updated=portal.Submit(one,v,a,Otp(a));Assert.AreEqual(2,updated.Applicant!.Revision);
        var current=store.LoadOrCreate();CollectionAssert.AreEqual(new[]{b.Id,a.Id},current.Workspace.Pending());
        Assert.AreEqual(FileStatus.Verified,current.Workspace.ReviewNext(Evidence(b)).Status);
        Assert.AreEqual(FileStatus.Verified,current.Workspace.ReviewNext(Evidence(a)).Status);store.Save(current.Workspace,current.Version);
        var reopened=new SqliteWorkspaceStore(Path.Combine(dir,"test.sqlite3")).LoadOrCreate().Workspace;
        Assert.IsTrue(reopened.CheckInvariant());Assert.AreEqual(0,reopened.Pending().Length);Assert.AreEqual(2,reopened.ReviewHistory(a.Id).Count);Assert.AreEqual(2,reopened.Rank(Labels.AllGroups,1).Count);
        Assert.IsTrue(portal.Load(two).Timeline.All(x=>x.Id==b.Id));
    }
    [TestMethod] public void SemesterOnlyAndIncorrectFamilyCannotRankEvenAfterRestart()
    {
        long v=Empty();var a=Form(id1,"0900000001",true);var user=One();
        var submitted=portal.Submit(user,v,a,Otp(a));var saved=store.LoadOrCreate();var evidence=Evidence(a);evidence.Extended!.Relatives.Clear();
        var reviewed=saved.Workspace.ReviewNext(evidence);Assert.AreEqual(FileStatus.NeedsCorrection,reviewed.Status);Assert.IsNull(reviewed.RankingTotal);store.Save(saved.Workspace,submitted.Version);
        var reloaded=store.LoadOrCreate().Workspace;Assert.AreEqual(0,reloaded.Rank(Labels.AllGroups,10).Count);Assert.IsTrue(reloaded.CheckInvariant());Assert.IsTrue(reloaded.ReviewHistory(a.Id)[0].IssueCount>=2);
    }
    [TestMethod] public void DocumentRevisionAndRevokedAccountStayIsolated()
    {
        long v=Empty();var a=Form(id1,"0900000001");var one=One();var two=Two();
        var submitted=portal.Submit(one,v,a,Otp(a));accounts.RequireDocument(one,a.Id);
        byte[] data=System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n% synthetic storage fixture\n");
        long doc=store.AddDocument(submitted.Version,a.Id,1,SqliteWorkspaceStore.Kinds[0],"demo.pdf",data);
        Assert.ThrowsException<UnauthorizedAccessException>(()=>accounts.RequireDocument(two,a.Id));
        var saved=store.LoadOrCreate();saved.Workspace.ReviewNext(new ReviewDocuments(null,null));v=store.Save(saved.Workspace,saved.Version);
        var next=portal.Submit(one,v,a,Otp(a));Assert.AreEqual(1,store.Documents(next.Version,a.Id)[0].Revision);
        CollectionAssert.AreEqual(data,store.GetDocument(next.Version,a.Id,doc).Data);
        Assert.ThrowsException<InvalidOperationException>(()=>store.AddDocument(next.Version,a.Id,1,SqliteWorkspaceStore.Kinds[0],"old.pdf",data));
        accounts.Revoke(one);Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.Load(one));
        Assert.IsTrue(store.LoadOrCreate().Workspace.CheckInvariant());
    }
}
