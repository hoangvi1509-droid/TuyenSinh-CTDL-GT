using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class PracticeReviewTests
{
    private static Applicant Candidate(PracticeCase sample)
    {
        var d=PracticeProfiles.Create(sample,"TEST-53");
        d.Exam.Declaration=true;
        return new("TEST-53",d.Name,d.Group,8.4m,8.5m,9m,false,
            Registration:new(d.Birth,d.Exam.Years[2].School,"0900000001",d.Priority,d.Exam));
    }
    private static ReviewDocuments Evidence(Applicant a,ExtendedEvidence e)
    {
        var y=e.Years[2];
        return new(new(a.Id,e.TranscriptName,e.TranscriptBirth,y.School,y.Marks[0]!.Value,8.5m,9m),null,e);
    }
    [TestMethod]
    public void CompleteExampleStillNeedsHumanReviewAndDoesNotCopyChangedClaims()
    {
        var a=Candidate(PracticeCase.MinhAnh);
        var e=PracticeReview.Transcription(PracticeCase.MinhAnh);
        Assert.IsFalse(e.RelationshipReviewed);
        Assert.AreEqual(1,DocumentVerifier.Compare(a,Evidence(a,e)).Items.Count(x=>!x.Matches));
        e.RelationshipReviewed=true;
        Assert.IsTrue(DocumentVerifier.Compare(a,Evidence(a,e)).Passed);
        a.Registration!.Form2026!.Years[1].Marks[0]=9.9m;
        var check=DocumentVerifier.Compare(a,Evidence(a,PracticeReview.Transcription(PracticeCase.MinhAnh)));
        Assert.IsTrue(check.Items.Any(x=>x.Field=="Lớp 11 / Toán"&&!x.Matches));
    }
    [TestMethod]
    public void IncompleteExampleExplainsExactlyFourIndependentIssues()
    {
        var a=Candidate(PracticeCase.NgocLinh);
        var e=PracticeReview.Transcription(PracticeCase.NgocLinh);
        e.RelationshipReviewed=true;
        Assert.AreEqual("",e.FamilyMartyr);
        Assert.AreEqual(7.5m,e.Years[2].Marks[0]!.Value);
        var check=DocumentVerifier.Compare(a,Evidence(a,e));
        CollectionAssert.AreEquivalent(new[]{"Học bạ / Ngày sinh","Lớp 12 / Toán","Giấy chứng nhận gia đình liệt sĩ","IELTS / Overall"},
            check.Items.Where(x=>!x.Matches).Select(x=>x.Field).ToArray());
        Assert.AreEqual("2008-03-15",e.IeltsBirth);
        Assert.AreEqual("2008-03-18",e.TranscriptBirth);
    }
    [TestMethod]
    public void OldAndNewChecklistsBothSurviveSnapshotReplay()
    {
        foreach(bool current in new[]{false,true})
        {
            var ws=new AdmissionWorkspace();
            var a=Candidate(PracticeCase.NgocLinh);
            var otp=new DemoPhoneVerification();
            string phone=a.Registration!.Phone;
            Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,phone),a.Id,phone));
            ws.SubmitRegistration(a,otp);
            var e=PracticeReview.Transcription(PracticeCase.NgocLinh);
            e.ComparePresentCertificatesOnly=current;
            e.RelationshipReviewed=true;
            ws.ReviewNext(Evidence(a,e),"Kiểm tra mẫu");
            var restored=AdmissionWorkspace.Restore(ws.SnapshotJson());
            Assert.IsTrue(restored.CheckInvariant());
            Assert.AreEqual(current?4:5,restored.Find(a.Id)!.Check!.Items.Count(x=>!x.Matches));
        }
    }
    [TestMethod]
    public void PracticeImportRequiresHeldProfileAndUnmodifiedFilesThroughCommit()
    {
        string folder=Path.Combine(Path.GetTempPath(),"ts-review-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(folder,"practice.sqlite3"));
            var ws=new AdmissionWorkspace();
            var a=Candidate(PracticeCase.MinhAnh);
            var otp=new DemoPhoneVerification();
            string phone=a.Registration!.Phone;
            Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,phone),a.Id,phone));
            ws.SubmitRegistration(a,otp);
            var version=store.Save(ws,store.LoadOrCreate().Version,reset:true);
            var accounts=new DemoAccounts();
            var staff=new StaffReviewWorkflow(store,accounts);
            var officer=accounts.SignIn("canbo","CanBo!Demo22")!;
            var other=accounts.SignIn("canbo2","CanBo2!Demo22")!;
            var token=staff.Claim(officer,version,a.Id,1).Token;
            Assert.ThrowsException<InvalidOperationException>(()=>staff.PracticeEvidence(officer,version,token,a.Id,1));
            foreach(var f in PracticeProfiles.Pictures(PracticeCase.MinhAnh))
                store.AddDocument(version,a.Id,1,f.Kind,f.Name,f.Bytes);
            Assert.ThrowsException<InvalidOperationException>(()=>staff.PracticeEvidence(other,version,token,a.Id,1));
            var e=staff.PracticeEvidence(officer,version,token,a.Id,1);
            e.RelationshipReviewed=true;
            var extra=PracticeProfiles.Pictures(PracticeCase.MinhAnh).First();
            store.AddDocument(version,a.Id,1,extra.Kind,extra.Name,extra.Bytes);
            Assert.ThrowsException<InvalidOperationException>(()=>staff.Complete(officer,version,token,a.Id,1,Evidence(a,e),"",true));
            Assert.AreEqual(FileStatus.Pending,store.LoadOrCreate().Workspace.Find(a.Id)!.Status);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
