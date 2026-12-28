using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class CandidateFormChecklistTests
{
    [TestMethod] public void NextRequiredPrefersCurrentStepThenEarliestOutstandingError()
    {
        FormChecklistItem[] rows=[new(1,"Ngày sinh",""),new(3,"Lưu ý","",false),new(3,"Trường",""),new(3,"Toán","")];
        Assert.AreSame(rows[2],CandidateFormChecklist.NextRequired(rows,3));
        Assert.AreSame(rows[0],CandidateFormChecklist.NextRequired(rows,2));
        Assert.AreSame(rows[0],CandidateFormChecklist.NextRequired(rows,5));
    }
    [TestMethod] public void OptionalNotesAndCompletedFormDoNotBlockReview()
    {
        Assert.IsNull(CandidateFormChecklist.NextRequired([new(3,"Lưu ý","",false)],3));
        Assert.IsNull(CandidateFormChecklist.NextRequired([],5));
    }

    private const string Phone="0900000001";
    private static CandidateDraft Sample()=>new("Thí sinh mẫu","2008-01-01","Nhóm A",RegistrationRules.NoPriority,Exam2026.Sample(),1);
    private static List<FormChecklistItem> Inspect(CandidateDraft d)=>CandidateFormChecklist.Inspect(d,Phone);
    private static void DomainValidate(CandidateDraft d)=>RegistrationRules.Validate(new(d.Birth,d.Exam.Years[2].School,Phone,d.Priority,d.Exam));
    [TestMethod] public void CompleteSampleHasNoIssues()
    {
        var d=Sample();Assert.AreEqual(0,Inspect(d).Count);DomainValidate(d);
    }
    [TestMethod] public void BlankDraftReturnsMultipleOrderedIssuesAcrossSteps()
    {
        var d=new CandidateDraft("","","Nhóm A",RegistrationRules.NoPriority,new(),1);
        var items=Inspect(d);
        Assert.IsTrue(items.Count(x=>x.BlocksReview)>8);
        for(int step=1;step<=4;step++)Assert.IsTrue(items.Any(x=>x.Step==step&&x.BlocksReview));
        CollectionAssert.AreEqual(items.Select(x=>x.Step).Order().ToArray(),items.Select(x=>x.Step).ToArray());
        Assert.IsTrue(items.Any(x=>x.Field=="Họ tên mẫu"));
        Assert.IsTrue(items.Any(x=>x.Field=="Mã ban sơ tuyển"));
        Assert.ThrowsException<ArgumentException>(()=>DomainValidate(d));
    }
    [TestMethod] public void InvalidBirthIdentityAndMeasurementsMappedToCorrectFields()
    {
        var d=Sample() with {Birth="2008-02-30",Name="  "};d.Exam.Identity="123456789";d.Exam.Height=301;d.Exam.Weight=0;
        var items=Inspect(d);
        foreach(string label in new[]{"Họ tên mẫu","Ngày sinh (yyyy-MM-dd)","Mã căn cước giả lập (CC-MAU-...)","Chiều cao (cm)","Cân nặng (kg)"})
            Assert.IsTrue(items.Any(x=>x.Field==label&&x.BlocksReview),label);
        Assert.IsFalse(items.Any(x=>x.Message.Contains("123456789")));
    }
    [TestMethod] public void YearSpecificErrorsMapToGridLabels()
    {
        var d=Sample();d.Exam.Years[0].School="";d.Exam.Years[1].Marks[2]=10.1m;d.Exam.Years[2].Academic="";
        var items=Inspect(d);
        foreach(string label in new[]{"Trường lớp 10","Hóa học lớp 11","Học tập lớp 12"})
            Assert.IsTrue(items.Any(x=>x.Step==3&&x.Field==label&&x.BlocksReview),label);
        Assert.ThrowsException<ArgumentException>(()=>DomainValidate(d));
    }
    [TestMethod] public void SemesterOnlyIsNonBlockingIfAnnualValuesAreEmpty()
    {
        var d=Sample();var y=d.Exam.Years[2];y.Period=SchoolYear.FirstSemester;y.Academic=y.Conduct="";Array.Clear(y.Marks,0,y.Marks.Length);
        y.Term1Marks[0]=8;var items=Inspect(d);
        Assert.IsFalse(items.Any(x=>x.BlocksReview));Assert.IsTrue(items.Any(x=>!x.BlocksReview&&x.Message.Contains("bổ sung")));
        DomainValidate(d);
    }
    [TestMethod] public void SemesterOnlyWithAnnualDataProducesBlockingErrors()
    {
        var d=Sample();d.Exam.Years[2].Period=SchoolYear.FirstSemester;var items=Inspect(d);
        Assert.IsTrue(items.Any(x=>x.Field=="Toán lớp 12"&&x.BlocksReview));
        Assert.IsTrue(items.Any(x=>x.Field=="Học tập lớp 12"&&x.BlocksReview));
        Assert.ThrowsException<ArgumentException>(()=>DomainValidate(d));
    }
    [TestMethod] public void MissingRankingScoresAreReminderNotRejection()
    {
        var d=Sample();d.Exam.Years[2].Marks[0]=null;
        Assert.IsFalse(Inspect(d).Any(x=>x.BlocksReview));
        Assert.IsTrue(Inspect(d).Any(x=>!x.BlocksReview&&x.Message.Contains("chưa xếp hạng")));
        DomainValidate(d);
    }
    [TestMethod] public void IeltsAndDeclarationFollowExistingConditionalRules()
    {
        var d=Sample();d.Exam.LanguageCertificate="IELTS";d.Exam.IeltsBand=6.3m;d.Exam.Declaration=false;
        Assert.IsTrue(Inspect(d).Any(x=>x.Step==4&&x.Field=="IELTS Overall"&&x.BlocksReview));
        Assert.IsTrue(Inspect(d).Any(x=>x.Step==4&&x.Field=="Xác nhận thông tin khai báo mô phỏng"&&x.BlocksReview));
        Assert.ThrowsException<ArgumentException>(()=>DomainValidate(d));
        d.Exam.IeltsBand=6.5m;d.Exam.Declaration=true;Assert.AreEqual(0,Inspect(d).Count);DomainValidate(d);
        d.Exam.LanguageCertificate="Không khai";d.Exam.IeltsBand=null;Assert.AreEqual(0,Inspect(d).Count);
    }
    [TestMethod] public void MalformedArraysAndInvalidSemesterScoresAreReportedWithoutCrash()
    {
        var d=Sample();d.Exam.Years[0].Marks=new decimal?[1];d.Exam.Years[1].Term1Marks[0]=-1;
        Assert.IsTrue(Inspect(d).Any(x=>x.Field=="Bảng điểm lớp 10"&&x.BlocksReview));
        Assert.IsTrue(Inspect(d).Any(x=>x.Field=="Dữ liệu HK I lớp 11"&&x.BlocksReview));
        d.Exam.Years=[];Assert.IsTrue(Inspect(d).Any(x=>x.Step==3&&x.BlocksReview));
    }
    [TestMethod] public void DocumentSuggestionsMatchAfterSubmissionAndCombineOtherNotes()
    {
        var d=Sample() with {Priority=RegistrationRules.FamilyPriority};d.Exam.LanguageCertificate="IELTS";
        var preview=PortalChecklist.Suggest(d.Priority,d.Exam);
        var a=new Applicant("WEB-MAU","Mẫu","Nhóm A",8,8,8,false,Registration:new(d.Birth,d.Exam.Years[2].School,Phone,d.Priority,d.Exam));
        var stored=PortalChecklist.Build(a,Array.Empty<StoredDocument>());
        Assert.AreEqual(8,preview.Count);CollectionAssert.AreEqual(preview.Select(x=>x.Kind).ToArray(),stored.Select(x=>x.Kind).ToArray());
        d.Exam.LanguageCertificate="Khác";var other=PortalChecklist.Suggest("Ưu tiên A (mẫu)",d.Exam);
        var item=other.Single(x=>x.Kind=="Chứng từ khác");StringAssert.Contains(item.Note,"ưu tiên");StringAssert.Contains(item.Note,"ngoại ngữ");
    }
    [TestMethod] public void BmiPreviewHandlesExtremeNumbersWithoutCrashing()
    {
        var f=Exam2026.Sample();Assert.AreEqual(19.5m,f.BMI!.Value);
        f.Height=decimal.MaxValue;Assert.IsNull(f.BMI);
        f.Height=0.0000000000000000000000000001m;Assert.IsNull(f.BMI);
        f.Height=160;f.Weight=decimal.MaxValue;Assert.IsNull(f.BMI);
    }
}
