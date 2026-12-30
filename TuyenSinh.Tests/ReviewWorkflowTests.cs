using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using System.Text.Json;
namespace TuyenSinh.Tests;

[TestClass]
public class ReviewWorkflowTests
{
    private const string Phone = "0900000001";
    private static Applicant Form(string id = "HS037") => new(id,"Thí sinh mẫu","Nhóm A",8,8.5m,9,false,
        Registration:new("2008-01-01","THPT mẫu",Phone,RegistrationRules.NoPriority));
    private static ReviewDocuments Docs(string id = "HS037") => new(new(id,"Thí sinh mẫu","2008-01-01","THPT mẫu",8,8.5m,9),null);
    private static DemoPhoneVerification Confirmed(string id = "HS037")
    { var v = new DemoPhoneVerification(); var code = v.Issue("Demo@12345",id,Phone); Assert.IsTrue(v.Confirm(code,id,Phone)); return v; }
    private static AdmissionWorkspace Failed()
    { var w = new AdmissionWorkspace(); w.SubmitRegistration(Form(),Confirmed()); w.ReviewNext(new ReviewDocuments(null,null),"Thiếu học bạ mẫu"); return w; }

    [TestMethod] public void FailedReviewRecordsIssuesAndNote()
    {
        var w=Failed();var history=w.ReviewHistory(" hs037 ");
        Assert.AreEqual(1,history.Count);Assert.AreEqual(1,history[0].IssueCount);Assert.AreEqual("Thiếu học bạ mẫu",history[0].Note);
        Assert.AreEqual(FileStatus.NeedsCorrection,history[0].Outcome);Assert.AreEqual(1,history[0].Revision);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void SupplementGoesToTailAndDoesNotChangeDeclaration()
    {
        var w=Failed();w.SubmitRegistration(Form("HS038"),Confirmed("HS038"));w.ResubmitEvidence("HS037","Bổ sung học bạ");
        CollectionAssert.AreEqual(new[]{"HS038","HS037"},w.Pending());var a=w.Find("HS037")!;
        Assert.AreEqual(1,a.Revision);Assert.AreEqual(FileStatus.Pending,a.Status);Assert.IsNull(a.Check);Assert.IsNull(a.Evidence);
        Assert.AreEqual(0,w.Rank(Labels.AllGroups,10).Count);Assert.AreEqual(1,w.ReviewHistory(a.Id).Count);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void RecheckRequiresFullEvidenceAndPreservesOldRound()
    {
        var w=Failed();w.ResubmitEvidence("HS037","Bổ sung học bạ");Assert.ThrowsException<InvalidOperationException>(()=>w.ReviewNext());
        Assert.AreEqual(FileStatus.Verified,w.ReviewNext(Docs(),"Đã đối chiếu").Status);var rounds=w.ReviewHistory("HS037");
        Assert.AreEqual(2,rounds.Count);Assert.AreEqual(FileStatus.NeedsCorrection,rounds[0].Outcome);Assert.AreEqual(FileStatus.Verified,rounds[1].Outcome);
        Assert.IsTrue(rounds[0].Sequence<rounds[1].Sequence);Assert.AreEqual(1,w.Rank(Labels.AllGroups,10).Count);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void RepeatedSupplementCannotDuplicateQueue()
    {
        var w=Failed();w.ResubmitEvidence("HS037","Bổ sung");Assert.ThrowsException<InvalidOperationException>(()=>w.ResubmitEvidence("HS037","Lặp"));
        CollectionAssert.AreEqual(new[]{"HS037"},w.Pending());Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void InvalidNotesDoNotMutateState()
    {
        var w=Failed();Assert.ThrowsException<ArgumentException>(()=>w.ResubmitEvidence("HS037","  "));Assert.ThrowsException<ArgumentException>(()=>w.ResubmitEvidence("HS037",new string('x',501)));
        Assert.AreEqual(FileStatus.NeedsCorrection,w.Find("HS037")!.Status);Assert.AreEqual(0,w.Pending().Length);
        w.ResubmitEvidence("HS037","Bổ sung");Assert.ThrowsException<ArgumentException>(()=>w.ReviewNext(Docs(),new string('x',501)));
        Assert.AreEqual(1,w.Pending().Length);Assert.AreEqual(1,w.ReviewHistory().Count);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void EditRequiresOtpAndIncrementsRevision()
    {
        var w=Failed();var changed=Form() with { Name="Tên mẫu mới" };
        Assert.ThrowsException<InvalidOperationException>(()=>w.SubmitRegistration(changed,new DemoPhoneVerification(),true));
        w.SubmitRegistration(changed,Confirmed(),true);Assert.AreEqual(2,w.Find("HS037")!.Revision);Assert.AreEqual(1,w.ReviewHistory()[0].Revision);
        var d=Docs();w.ReviewNext(d with {Transcript=d.Transcript! with {Name="Tên mẫu mới"}});
        Assert.AreEqual(2,w.ReviewHistory()[1].Revision);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void ArchiveRetainsRoundsAndBlocksSupplement()
    {
        var w=Failed();w.Archive("HS037");Assert.ThrowsException<InvalidOperationException>(()=>w.ResubmitEvidence("HS037","Bổ sung"));
        Assert.AreEqual(1,w.ReviewHistory().Count);Assert.AreEqual(0,w.Pending().Length);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void HistoryIsSnapshotAndExported()
    {
        var w=Failed();var copy=w.ReviewHistory();copy[0].Items[0]=new("Sai","","",true);
        Assert.AreEqual(1,w.ReviewHistory()[0].IssueCount);
        using var json=JsonDocument.Parse(w.ExportJson());Assert.AreEqual(1,json.RootElement.GetProperty("ReviewRounds").GetArrayLength());
        Assert.IsTrue(w.ApplicantTimeline("HS037").Count>=3);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void VerifiedAndLegacyCannotUseEvidenceResubmission()
    {
        var w=new AdmissionWorkspace();w.SubmitRegistration(Form(),Confirmed());w.ReviewNext(Docs());
        Assert.ThrowsException<InvalidOperationException>(()=>w.ResubmitEvidence("HS037","Bổ sung"));
        w.Add(new("OLD","Mẫu cũ","Nhóm A",8,8,8,false));w.ReviewNext();Assert.ThrowsException<InvalidOperationException>(()=>w.ResubmitEvidence("OLD","Bổ sung"));Assert.IsTrue(w.CheckInvariant());
    }
}
