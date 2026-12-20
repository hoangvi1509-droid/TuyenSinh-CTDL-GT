using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class CorrectionGuideTests
{
    [TestMethod]
    public void AllThirtyScoresPointToTheCorrectYearAndImage()
    {
        foreach(var subject in Exam2026.Subjects)
            for(int grade=10;grade<=12;grade++)
            {
                var target=CorrectionGuide.For($"Lớp {grade} / {subject}");
                Assert.AreEqual(3,target.Step);
                Assert.AreEqual($"{subject} lớp {grade}",target.Field);
                Assert.AreEqual($"Học bạ lớp {grade}",target.DocumentKind);
            }
    }

    [TestMethod]
    public void FourIssuesHaveActionableDestinations()
    {
        Assert.AreEqual(new CorrectionTarget(1,"Ngày sinh (yyyy-MM-dd)","Bìa học bạ"),CorrectionGuide.For("Học bạ / Ngày sinh"));
        Assert.AreEqual(new CorrectionTarget(3,"Toán lớp 12","Học bạ lớp 12"),CorrectionGuide.For("Lớp 12 / Toán"));
        Assert.AreEqual(new CorrectionTarget(1,"Ưu tiên khai báo","Chứng nhận gia đình liệt sĩ"),CorrectionGuide.For("Giấy chứng nhận gia đình liệt sĩ"));
        Assert.AreEqual(new CorrectionTarget(4,"IELTS Overall","IELTS"),CorrectionGuide.For("IELTS / Overall"));
    }

    [TestMethod]
    public void UnknownAndStaffOnlyIssuesNeverPointAtUnrelatedCandidateFields()
    {
        Assert.AreEqual(new CorrectionTarget(),CorrectionGuide.For("Trường chưa được hỗ trợ"));
        Assert.AreEqual(new CorrectionTarget(),CorrectionGuide.For("Cán bộ rà soát quan hệ, định danh và chứng từ"));
        Assert.AreEqual(new CorrectionTarget(DocumentKind:"Danh sách thân nhân"),CorrectionGuide.For("Danh sách thân nhân"));
        Assert.AreEqual(new CorrectionTarget(DocumentKind:"Học bạ lớp 11"),CorrectionGuide.For("Lớp 11 / Chưa biết"));
        Assert.AreEqual(new CorrectionTarget(),CorrectionGuide.For("Lớp 13 / Toán"));
    }
}
