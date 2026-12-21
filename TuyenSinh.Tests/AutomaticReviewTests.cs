using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;
namespace TuyenSinh.Tests;

[TestClass]
public class AutomaticReviewTests
{
    private static Applicant Sample()
    {
        var d=PracticeProfiles.Create(PracticeCase.MinhAnh,"WEB-AUTO");
        return new("WEB-AUTO",d.Name,d.Group,8.4m,8.5m,9,false,Registration:new(d.Birth,d.Exam.Years[2].School,"0900000001",d.Priority,d.Exam));
    }
    [TestMethod] public void AnnualDiscrepancyHasExactOriginAndLeavesApplicationIntact()
    {
        var a=Sample();
        string tsv=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bang_CaNam_gia_lap.tsv"));
        var inputs=AutomaticReview.Extract("Học bạ lớp 12",42,2,new("",tsv));
        var math=AutomaticReview.Compare(a,inputs).Single(x=>x.Check.FieldId=="year.12.math");
        Assert.AreEqual("difference",math.State);
        Assert.AreEqual(42L,math.Sources.Single().File);
        Assert.AreEqual(2,math.Sources[0].Page);
        Assert.IsTrue(math.Sources[0].Box?.Width>0);
        Assert.AreEqual(8.4m,a.Registration!.Form2026!.Years[2].Marks[0]!.Value);
    }
    [TestMethod] public void MissingAndConflictingAreNotMismatches()
    {
        var rows=AutomaticReview.Compare(Sample(),[new("cover.birth","2008-01-01",1,1,null),new("cover.birth","2008-01-02",2,1,null)]);
        Assert.AreEqual("conflict",rows.Single(r=>r.Check.FieldId=="cover.birth").State);
        Assert.IsTrue(rows.All(r=>r.State is "conflict" or "manual"));
    }
    [TestMethod] public void FocusEditingRejectsWholeSetAndPreservesOtherYears()
    {
        var a=Sample();var e=new ExtendedEvidence();
        var fields=DeskField.For(a,e,"Học bạ lớp 12");
        fields.Single(x=>x.Key=="year.12.math").Value="7,8";
        var physics=fields.Single(x=>x.Key=="year.12.physics");physics.Value="12";
        Assert.ThrowsException<ArgumentException>(()=>DeskField.Commit(a,e,"Học bạ lớp 12",fields));
        Assert.IsNull(e.Years[2].Marks[0]);
        physics.Value="8";
        Assert.AreEqual(2,DeskField.Commit(a,e,"Học bạ lớp 12",fields));
        Assert.AreEqual(7.8m,e.Years[2].Marks[0]!.Value);
        Assert.IsNull(e.Years[0].Marks[0]);
        Assert.AreEqual(8.4m,a.Registration!.Form2026!.Years[2].Marks[0]!.Value);
    }
    [TestMethod] public void StaleOrMismatchedEditorIsRejected()
    {
        var a=Sample();var e=new ExtendedEvidence();
        var fields=DeskField.For(a,e,"IELTS");e.IeltsBand=5;
        Assert.ThrowsException<InvalidOperationException>(()=>DeskField.Commit(a,e,"IELTS",fields));
        Assert.ThrowsException<InvalidOperationException>(()=>DeskField.Commit(a,e,"Bìa học bạ",fields));
        Assert.AreEqual(5m,e.IeltsBand!.Value);
    }
    [TestMethod] public void CoverAndIeltsAreReadIndependently()
    {
        var data=AutomaticReview.Extract("Bìa học bạ",1,1,new("Họ và tên: Nguyễn Minh Anh",""));
        data.AddRange(AutomaticReview.Extract("IELTS",2,1,new("Overall Band Score: 5.5","")));
        var rows=AutomaticReview.Compare(Sample(),data);
        Assert.AreEqual("match",rows.Single(r=>r.Check.FieldId=="cover.name").State);
        Assert.AreEqual("difference",rows.Single(r=>r.Check.FieldId=="ielts.overall").State);
        Assert.AreEqual("manual",rows.Single(r=>r.Check.FieldId=="family.relatives").State);
    }
}
