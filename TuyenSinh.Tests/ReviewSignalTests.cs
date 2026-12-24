using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;
namespace TuyenSinh.Tests;

[TestClass] public class ReviewSignalTests
{
    private static Applicant Example()=>new("A","Mẫu","Nhóm A",8,8,9,false,
        Registration:new("2008-01-01","THPT","0900000001",RegistrationRules.NoPriority,Exam2026.Sample()));
    private static StoredDocument Doc(long id,string name="a.png")=>new(id,"A",1,"Bìa học bạ",name,"image/png",100,"");
    [TestMethod] public void AnotherFileAndOlderRevisionAreNotEvidence()
    {
        var a=Example() with {Revision=2};
        var rows=ReviewSignals.Inspect(a,[Doc(1),Doc(2) with {ApplicantId="B",Revision=2}],[]);
        Assert.AreEqual(1,rows.Count(x=>x.Rule=="previous"));
        Assert.AreEqual(3,rows.Count(x=>x.Rule=="missing"));
    }
    [TestMethod] public void NamesakeDocumentsUseFileIds()
    {
        var row=ReviewSignals.Inspect(Example(),[Doc(1),Doc(2,"A.PNG")],[]).Single(x=>x.Rule=="namesake");
        StringAssert.Contains(row.Evidence,"#1, #2");
    }
    [TestMethod] public void ZeroMissingAndReassessmentAreDifferent()
    {
        var a=Example();var y=a.Registration!.Form2026!.Years[0];
        bool Warning()=>ReviewSignals.Inspect(a,[],[]).Any(x=>x.Rule=="term-range");
        y.Term1Marks[0]=0;Assert.IsFalse(Warning());
        y.Term2Marks[0]=6;Assert.IsTrue(Warning());
        y.ReassessmentMarks[0]=8;Assert.IsFalse(Warning());
        y.ReassessmentMarks[0]=null;y.Period=SchoolYear.FirstSemester;Assert.IsFalse(Warning());
    }
    [TestMethod] public void OnlyTwoLatestRoundsCount()
    {
        ReviewRound Round(long no,bool match=false)=>new(no,DateTimeOffset.UnixEpoch,"A",1,match?FileStatus.Verified:FileStatus.NeedsCorrection,"",[new("Ngày sinh","a","b",match)]);
        Assert.IsTrue(ReviewSignals.Inspect(Example(),[],[Round(2),Round(1)]).Any(x=>x.Rule=="repeat"));
        Assert.IsFalse(ReviewSignals.Inspect(Example(),[],[Round(2),Round(3,true),Round(1)]).Any(x=>x.Rule=="repeat"));
    }
    [TestMethod] public void ImpossibleTimelineDoesNotChangeStatus()
    {
        var a=Example();a.Registration!.Form2026!.GraduationYear="2007";
        Assert.IsTrue(ReviewSignals.Inspect(a,[],[]).Any(x=>x.Rule=="timeline"));
        Assert.AreEqual(FileStatus.Pending,a.Status);
    }
}
