using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class CorrectionProgressTests
{
    private static CheckItem Issue(string id,string evidence)=>new(ReviewFields.StorageName(id),"Giá trị hiển thị cũ",evidence,false);

    private static (Applicant Saved,CandidateDraft Draft,ReviewRound Round) Sample()
    {
        var d=PracticeProfiles.Create(PracticeCase.NgocLinh,"TEST-65");
        var saved=new Applicant("TEST-65",d.Name,d.Group,8.4m,8.5m,9m,false,
            Registration:new(d.Birth,d.Exam.Years[2].School,"0900000001",d.Priority,d.Exam.Copy()));
        var round=new ReviewRound(1,DateTimeOffset.UtcNow,saved.Id,saved.Revision,FileStatus.NeedsCorrection,"",
            [new CheckItem("Họ tên","A","A",true),Issue("cover.birth","2008-03-18"),Issue("year.12.math","7.5"),
             Issue("family.certificate","Thiếu"),Issue("ielts.overall","6")]);
        return (saved,d,round);
    }

    [TestMethod]
    public void UsesSavedFieldsAndNeverTreatsAChangedValueAsVerified()
    {
        var (a,d,r)=Sample();
        d.Exam.Years[2].Marks[0]=7.9m;
        d.Exam.IeltsBand=6m;
        var rows=CorrectionProgress.Compare(r,a,d);
        Assert.AreEqual(4,rows.Count);
        Assert.AreEqual(2,rows.Count(x=>x.Changed));
        Assert.AreEqual("8,4",rows[1].Previous);
        Assert.AreEqual("7,9",rows[1].Current);
        Assert.IsFalse(rows[1].Item.Matches);
        Assert.AreEqual("2008-03-15",rows[0].Current);
        Assert.AreEqual("Thiếu",rows[2].Item.Evidence);
        Assert.AreEqual(4,r.IssueCount);
    }

    [TestMethod]
    public void RestoreIsSingleCellAndStaleClicksHaveNoEffect()
    {
        var (a,d,r)=Sample();
        d.Exam.Years[2].Marks[0]=7.5m;
        d.Exam.IeltsBand=6m;
        d.Exam.Declaration=true;
        var row=CorrectionProgress.Compare(r,a,d)[1];
        d.Exam.Years[2].Marks[0]=7.4m;
        Assert.IsFalse(CorrectionProgress.RestoreNumber(r,a,d,row));
        Assert.AreEqual(7.4m,d.Exam.Years[2].Marks[0]!.Value);
        Assert.IsTrue(d.Exam.Declaration);
        Assert.IsTrue(CorrectionProgress.RestoreNumber(r,a,d,CorrectionProgress.Compare(r,a,d)[1]));
        Assert.AreEqual(8.4m,d.Exam.Years[2].Marks[0]!.Value);
        Assert.AreEqual(6m,d.Exam.IeltsBand!.Value);
        Assert.IsFalse(d.Exam.Declaration);
        Assert.IsTrue(CorrectionProgress.RestoreNumber(r,a,d,CorrectionProgress.Compare(r,a,d)[3]));
        Assert.AreEqual(7m,d.Exam.IeltsBand!.Value);
        Assert.AreEqual(8.4m,a.Registration!.Form2026!.Years[2].Marks[0]!.Value);
    }

    [TestMethod]
    public void UnknownPaperAndHiddenScoreRequireSeparateReview()
    {
        var (a,d,r)=Sample();
        d.Exam.LanguageCertificate="Không khai";
        d.Exam.Years[2].Period=SchoolYear.FirstSemester;
        d.Exam.Years[2].Marks[0]=null;
        var rows=CorrectionProgress.Compare(r with{Items=[..r.Items,Issue("family.merit","Thiếu"),new("Nhãn cũ","A","B",false)]},a,d);
        Assert.IsFalse(rows[1].CanRestore);
        Assert.IsFalse(rows[3].CanRestore);
        Assert.AreEqual("Chứng chỉ ngoại ngữ",rows[3].Target.Field);
        Assert.AreEqual(2,rows.Count(x=>!x.Comparable));
        Assert.AreEqual("document",rows[^1].State);
        Assert.IsFalse(rows[^1].Changed);
    }

    [TestMethod]
    public void RejectsAnotherRevisionOrApplicantAndSeparatesGrades()
    {
        var (a,d,r)=Sample();
        Assert.ThrowsException<ArgumentException>(()=>CorrectionProgress.Compare(r with{Revision=a.Revision+1},a,d));
        Assert.ThrowsException<ArgumentException>(()=>CorrectionProgress.Compare(r with{ApplicantId="OTHER"},a,d));
        d.Exam.Years[0].Marks[0]=8.3m;
        d.Exam.IeltsBand=7.00m;
        var rows=CorrectionProgress.Compare(r with{Items=[..r.Items,Issue("year.10.math","8.5")]},a,d);
        Assert.AreEqual(1,rows.Count(x=>x.Changed));
        Assert.AreEqual("year.10.math",rows.Single(x=>x.Changed).Item.FieldId);
    }
}
