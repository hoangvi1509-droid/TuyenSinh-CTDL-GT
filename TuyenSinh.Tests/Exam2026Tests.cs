using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;
[TestClass] public class Exam2026Tests
{
    private static Applicant Form(bool ielts=false){var f=Exam2026.Sample();if(ielts){f.LanguageCertificate="IELTS";f.IeltsBand=6.5m;}return new("HS037","Thí sinh mẫu","Nhóm A",8.4m,8.5m,9,false,Registration:new("2008-01-01","THPT mô phỏng","0900000001",RegistrationRules.FamilyPriority,f));}
    private static ReviewDocuments Docs(Applicant a){var d=a.Registration!;var f=d.Form2026!;var e=new ExtendedEvidence{TranscriptName=a.Name,TranscriptBirth=d.BirthDate,TranscriptSex=f.Sex,TranscriptBirthplace=f.Birthplace,TranscriptEthnicity=f.Ethnicity,Years=f.Copy().Years,HasFamilyCertificate=true,HasMeritCertificate=true,FamilyMartyr="Người ghi công mẫu",MeritMartyr="Người ghi công mẫu",FamilyReference="BANG-MAU",MeritReference="BANG-MAU",RelationshipReviewed=true,HasIelts=true,IeltsName="THI SINH MAU",IeltsBirth=d.BirthDate,IeltsIdentity=f.Identity,IeltsBand=f.IeltsBand,IeltsTrf="TRF-MAU"};e.Relatives.Add(new(){Name=a.Name,Birth="2008",Relationship="Con (mẫu)"});return new(new(a.Id,a.Name,d.BirthDate,d.School,a.Score1,a.Score2,a.Score3),null,e);}
    [TestMethod] public void RecheckOfVerifiedFormKeepsHistoricalResult()
    {
        var a=Form();var phone=a.Registration!.Phone;
        var otp=new DemoPhoneVerification();
        Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,phone),a.Id,phone));
        var ws=new AdmissionWorkspace();ws.SubmitRegistration(a,otp);
        Assert.AreEqual(FileStatus.Verified,ws.ReviewNext(Docs(a)).Status);
        ws.ReopenReview(a.Id,1,ws.ReviewHistory(a.Id).Single().Sequence);
        Assert.AreEqual(FileStatus.Pending,ws.Find(a.Id)!.Status);
        Assert.AreEqual(FileStatus.Verified,ws.ReviewHistory(a.Id).Single().Outcome);
        Assert.IsTrue(ws.CheckInvariant());
    }
    [TestMethod] public void ThreeYearsAndFamilyMatch(){var a=Form();Assert.IsTrue(DocumentVerifier.Compare(a,Docs(a)).Passed);}
    [TestMethod] public void GradeTenMismatch(){var a=Form();var d=Docs(a);d.Extended!.Years[0].Marks[0]=5;Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void MissingDeclaredMark(){var a=Form();var d=Docs(a);d.Extended!.Years[1].Marks[1]=null;Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void MissingMeritCertificate(){var a=Form();var d=Docs(a);d.Extended!.HasMeritCertificate=false;Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void DifferentMartyrOrRelative(){var a=Form();var d=Docs(a);d.Extended!.MeritMartyr="Khác";Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);d=Docs(a);d.Extended!.Relatives[0].Name="Khác";Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void HumanReviewRequired(){var a=Form();var d=Docs(a);d.Extended!.RelationshipReviewed=false;Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void IeltsNameNormalizationAndBand(){var a=Form(true);var d=Docs(a);Assert.IsTrue(DocumentVerifier.Compare(a,d).Passed);d.Extended!.IeltsBand=7;Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void IeltsIdentityMismatch(){var a=Form(true);var d=Docs(a);d.Extended!.IeltsIdentity="CC-MAU-KHAC";Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void MissingTranscript(){var a=Form();Assert.IsFalse(DocumentVerifier.Compare(a,Docs(a) with {Transcript=null}).Passed);}
    [TestMethod] public void SnapshotAndFifo(){var a=Form();var d=Docs(a);var w=new AdmissionWorkspace();var v=new DemoPhoneVerification();var code=v.Issue("Demo@12345",a.Id,a.Registration!.Phone);Assert.IsTrue(v.Confirm(code,a.Id,a.Registration.Phone));w.SubmitRegistration(a,v);a.Registration.Form2026!.Years[0].Marks[0]=1;Assert.AreEqual(FileStatus.Verified,w.ReviewNext(d).Status);d.Extended!.Years[0].Marks[0]=1;Assert.AreEqual(8m,w.Find(a.Id)!.Evidence!.Extended!.Years[0].Marks[0]!.Value);Assert.IsTrue(w.CheckInvariant());}

    private static Applicant Incomplete(){var a=Form();var y=a.Registration!.Form2026!.Years[2];y.Period=SchoolYear.FirstSemester;y.Academic=y.Conduct="";Array.Clear(y.Marks,0,y.Marks.Length);return a with {Score1=0,Score2=0,Score3=0};}
    private static DemoPhoneVerification Confirmed(Applicant a){var v=new DemoPhoneVerification();var phone=a.Registration!.Phone;var code=v.Issue("Demo@12345",a.Id,phone);Assert.IsTrue(v.Confirm(code,a.Id,phone));return v;}
    [TestMethod] public void SemesterOnlyAcceptedButRequiresCorrection(){var a=Incomplete();var w=new AdmissionWorkspace();w.SubmitRegistration(a,Confirmed(a));Assert.IsNull(w.Find(a.Id)!.RankingTotal);var d=Docs(a);d.Extended!.Years[2].Term1Marks[0]=8;Assert.AreEqual(FileStatus.NeedsCorrection,w.ReviewNext(d).Status);Assert.AreEqual(0,w.Rank(a.Group,10).Count);Assert.AreEqual(0,w.CountRange(0,30));Assert.IsTrue(w.CheckInvariant());}
    [TestMethod] public void SemesterNotAnnualEvenIfNumbersEqual(){var a=Form();var d=Docs(a);var y=d.Extended!.Years[2];y.Period=SchoolYear.FirstSemester;y.Term1Marks=(decimal?[])y.Marks.Clone();Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void PartialDeclarationRejectsAnnualNumbers(){var a=Incomplete();a.Registration!.Form2026!.Years[2].Marks[0]=8;Assert.ThrowsException<ArgumentException>(()=>a.Registration.Form2026.Validate());}
    [TestMethod] public void IncompleteThenFullCorrection(){var a=Incomplete();var w=new AdmissionWorkspace();w.SubmitRegistration(a,Confirmed(a));Assert.AreEqual(FileStatus.NeedsCorrection,w.ReviewNext(Docs(a)).Status);var full=Form();w.SubmitRegistration(full,Confirmed(full),true);Assert.AreEqual(FileStatus.Verified,w.ReviewNext(Docs(full)).Status);Assert.AreEqual(1,w.Rank(a.Group,10).Count);Assert.IsTrue(w.CheckInvariant());}
    [TestMethod] public void ExtraMarkMissingFromDeclaration(){var a=Form();var d=Docs(a);d.Extended!.Years[0].Marks[4]=7.5m;Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void NoChemistryDoesNotMeanZeroOrRank(){var a=Form();a.Registration!.Form2026!.Years[2].Marks[2]=null;a=a with {Score3=0};var w=new AdmissionWorkspace();w.SubmitRegistration(a,Confirmed(a));Assert.AreEqual(FileStatus.Verified,w.ReviewNext(Docs(a)).Status);Assert.IsNull(w.Find(a.Id)!.RankingTotal);Assert.AreEqual(0,w.Rank(a.Group,10).Count);Assert.AreEqual(0,w.CountRange(0,30));}
    [TestMethod] public void CoverMismatch(){var a=Form();var d=Docs(a);d.Extended!.TranscriptSex="Khác";Assert.IsFalse(DocumentVerifier.Compare(a,d).Passed);}
    [TestMethod] public void SemesterArraysDeepCopy(){var y=new SchoolYear();y.Term1Marks[0]=7.5m;y.Term2Marks[0]=8m;y.ReassessmentMarks[0]=9m;var c=y.Copy();y.Term1Marks[0]=1;y.Term2Marks[0]=2;y.ReassessmentMarks[0]=3;Assert.AreEqual(7.5m,c.Term1Marks[0]!.Value);Assert.AreEqual(8m,c.Term2Marks[0]!.Value);Assert.AreEqual(9m,c.ReassessmentMarks[0]!.Value);}
    [TestMethod] public void ResultAbbreviationMatches(){var a=Form();var d=Docs(a);d.Extended!.Years[0].Academic="T";d.Extended!.Years[0].Conduct="T";Assert.IsTrue(DocumentVerifier.Compare(a,d).Passed);}
}
