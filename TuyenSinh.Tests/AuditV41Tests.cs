using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json.Nodes;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;

[TestClass]
public class AuditV41Tests
{
    private static Applicant Form(string id="A", string identity="CC-MAU-A")
    {
        var f=Exam2026.Sample(); f.Identity=identity;
        return new(id,"Thí sinh mẫu", "Nhóm A",8.4m,8.5m,9,false,
            Registration:new("2008-01-01",f.Years[2].School,"0900000001",RegistrationRules.NoPriority,f));
    }
    private static DemoPhoneVerification Otp(Applicant a)
    {
        var v=new DemoPhoneVerification();var p=a.Registration!.Phone;
        Assert.IsTrue(v.Confirm(v.Issue("Demo@12345",a.Id,p),a.Id,p));return v;
    }
    private static ReviewDocuments Docs(Applicant a)
    {
        var d=a.Registration!;var f=d.Form2026!;
        return new(new(a.Id,a.Name,d.BirthDate,d.School,a.Score1,a.Score2,a.Score3),null,
            new ExtendedEvidence{TranscriptName=a.Name,TranscriptBirth=d.BirthDate,TranscriptSex=f.Sex,TranscriptBirthplace=f.Birthplace,TranscriptEthnicity=f.Ethnicity,Years=f.Copy().Years});
    }
    private static AdmissionWorkspace Verified()
    {
        var w=new AdmissionWorkspace();var a=Form();w.SubmitRegistration(a,Otp(a));
        Assert.AreEqual(FileStatus.Verified,w.ReviewNext(Docs(a)).Status);return w;
    }
    [TestMethod] public void DuplicateIdentityRejectedBeforeOtpConsumption()
    {
        var w=new AdmissionWorkspace();var a=Form();w.SubmitRegistration(a,Otp(a));
        var b=Form("B","CC-MAU-a");var otp=Otp(b);
        Assert.ThrowsException<InvalidOperationException>(()=>w.SubmitRegistration(b,otp));
        Assert.IsTrue(otp.IsVerified(b.Id,b.Registration!.Phone));CollectionAssert.AreEqual(new[]{"A"},w.Pending());Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void ArchiveDoesNotReleaseIdentity()
    {
        var w=new AdmissionWorkspace();var a=Form();w.SubmitRegistration(a,Otp(a));w.Archive(a.Id);
        var b=Form("B");Assert.ThrowsException<InvalidOperationException>(()=>w.SubmitRegistration(b,Otp(b)));Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void SameIdentityAllowedForOwnRevisionButNotAnotherOwner()
    {
        var w=new AdmissionWorkspace();var a=Form();var b=Form("B","CC-MAU-B");w.SubmitRegistration(a,Otp(a));w.SubmitRegistration(b,Otp(b));
        w.SubmitRegistration(a,Otp(a),true);Assert.AreEqual(2,w.Find("A")!.Revision);
        var bad=Form("A","CC-MAU-B");Assert.ThrowsException<InvalidOperationException>(()=>w.SubmitRegistration(bad,Otp(bad),true));
        Assert.AreEqual(2,w.Find("A")!.Revision);CollectionAssert.AreEqual(new[]{"B","A"},w.Pending());
    }
    [TestMethod] public void ReadApisCannotChangeDeclaredMarks()
    {
        var w=Verified();var rows=new[]{w.Find("A")!,w.All()[0],w.FindBinary("A")!,w.SearchPrefix("Thí")[0],w.Rank(Labels.AllGroups,1)[0].Applicant};
        foreach(var row in rows){row.Registration!.Form2026!.Years[2].Marks[0]=0;row.Evidence!.Extended!.Years[0].Marks[0]=1;row.Check!.Items[0]=new("Fake","","",false);}
        var a=w.Find("A")!;Assert.AreEqual(8.4m,a.Registration!.Form2026!.Years[2].Marks[0]!.Value);Assert.AreEqual(8m,a.Evidence!.Extended!.Years[0].Marks[0]!.Value);Assert.IsTrue(a.Check!.Passed);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void ReviewReturnDoesNotExposeInternalCheck()
    {
        var a=Form();var w=new AdmissionWorkspace();w.SubmitRegistration(a,Otp(a));var result=w.ReviewNext(Docs(a));result.Check!.Items[0]=new("Fake","","",false);result.Evidence!.Extended!.Years[0].Marks[0]=0;
        Assert.IsTrue(w.Find("A")!.Check!.Passed);Assert.IsTrue(w.CheckInvariant());
    }
    [TestMethod] public void BadSemesterArrayDoesNotConsumeOtp()
    {
        var a=Form();a.Registration!.Form2026!.Years[2].Term1Marks=new decimal?[2];var otp=Otp(a);var w=new AdmissionWorkspace();
        Assert.ThrowsException<ArgumentException>(()=>w.SubmitRegistration(a,otp));Assert.AreEqual(0,w.All().Count);Assert.IsTrue(otp.IsVerified(a.Id,a.Registration.Phone));
    }
    [TestMethod] public void InvalidEvidenceArrayLeavesFifoAndHistoryIntact()
    {
        var a=Form();var w=new AdmissionWorkspace();w.SubmitRegistration(a,Otp(a));var d=Docs(a);d.Extended!.Years[0].Term1Marks[0]=11;
        Assert.ThrowsException<ArgumentException>(()=>w.ReviewNext(d));CollectionAssert.AreEqual(new[]{"A"},w.Pending());Assert.AreEqual(0,w.ReviewHistory().Count);
    }
    [TestMethod] public void RestoreRejectsChangedEvidenceWithOldPassingCheck()
    {
        var w=Verified();var json=JsonNode.Parse(w.SnapshotJson())!;
        json["Applicants"]![0]!["Evidence"]!["Extended"]!["Years"]![0]!["Marks"]![0]=1m;
        Assert.ThrowsException<InvalidDataException>(()=>AdmissionWorkspace.Restore(json.ToJsonString()));
    }
    [TestMethod] public void RestoreRejectsMissingReviewHistoryForVerified()
    {
        var json=JsonNode.Parse(Verified().SnapshotJson())!;json["ReviewRounds"]=new JsonArray();
        Assert.ThrowsException<InvalidDataException>(()=>AdmissionWorkspace.Restore(json.ToJsonString()));
    }
    [TestMethod] public void RestoreRejectsDuplicateIdentityAcrossDifferentIds()
    {
        var w=new AdmissionWorkspace();var a=Form();var b=Form("B","CC-MAU-B");w.SubmitRegistration(a,Otp(a));w.SubmitRegistration(b,Otp(b));
        var json=JsonNode.Parse(w.SnapshotJson())!;json["Applicants"]![1]!["Registration"]!["Form2026"]!["Identity"]="CC-MAU-a";
        Assert.ThrowsException<InvalidDataException>(()=>AdmissionWorkspace.Restore(json.ToJsonString()));
    }
    [TestMethod] public void ValidSnapshotRetainsVerifiedAndRank()
    {
        var w=AdmissionWorkspace.Restore(Verified().SnapshotJson());Assert.IsTrue(w.CheckInvariant());Assert.AreEqual(1,w.Rank(Labels.AllGroups,1).Count);Assert.AreEqual(1,w.ReviewHistory("A").Count);
    }
}
