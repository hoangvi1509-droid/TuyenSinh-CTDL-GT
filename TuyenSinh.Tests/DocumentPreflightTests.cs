using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class DocumentPreflightTests
{
    [TestMethod] public void SuggestFromEvidenceAndHandleAccents()
    {
        var score=DocumentPreflight.Inspect(new(1,["HỌC BẠ    LỚP 12\nToán cả năm\nTrang 1/1"]));
        Assert.AreEqual("Học bạ lớp 12",score.Kind);
        Assert.AreEqual(0,score.Notes.Length);
        Assert.AreEqual("IELTS",DocumentPreflight.Inspect(new(1,["IELTS Test Report Form"])).Kind);
        Assert.AreEqual("Bằng Tổ quốc ghi công",DocumentPreflight.Inspect(new(1,["BANG TO QUOC GHI CONG"])).Kind);
        Assert.AreEqual("Chứng nhận gia đình liệt sĩ",DocumentPreflight.Inspect(new(1,["Giấy chứng nhận gia đình liệt sĩ"])).Kind);
    }

    [TestMethod] public void NoGuessFromUnknownOrConflictingText()
    {
        Assert.IsNull(DocumentPreflight.Inspect(new(1,["IELTS"])).Kind);
        Assert.IsNull(DocumentPreflight.Inspect(new(2,["Học bạ lớp 11","Học bạ lớp 12"])).Kind);
        Assert.IsNull(DocumentPreflight.Inspect(new(2,["IELTS Test Report Form","Danh sách thân nhân"])).Kind);
        Assert.IsNull(DocumentPreflight.Inspect(new(1,["Sơ yếu ngày 01/03/2008"])).Kind);
    }

    [TestMethod] public void MissingAndDuplicatePagesAreDistinct()
    {
        var missing=DocumentPreflight.Inspect(new(2,["Trang 1/3","Trang 3 trên 3"]));
        Assert.IsTrue(missing.Notes.Any(x=>x.Contains("thiếu trang")));
        Assert.IsTrue(missing.Notes.Any(x=>x.Contains("số trang 2")));
        var twice=DocumentPreflight.Inspect(new(2,["Page 1 of 2","Page 1 of 2"]));
        Assert.IsTrue(twice.Notes.Any(x=>x.Contains("lặp")));
        var reverse=DocumentPreflight.Inspect(new(2,["Page 2/2","Page 1/2"]));
        Assert.IsTrue(reverse.Notes.Any(x=>x.Contains("đảo")));
    }

    [TestMethod] public void NeverTreatUnscannedPagesAsAbsent()
    {
        var partial=DocumentPreflight.Inspect(new(8,["Trang 1/8","Trang 2/8","Trang 3/8","Trang 4/8"]));
        Assert.AreEqual(1,partial.Notes.Length);
        StringAssert.Contains(partial.Notes[0],"4 trang đầu");
        Assert.IsFalse(DocumentPreflight.Inspect(new(null,["Trang 1/9"])).Notes.Any(x=>x.Contains("thiếu trang")));
        Assert.IsTrue(DocumentPreflight.Inspect(new(1,[""])).Notes.Any(x=>x.Contains("chưa đọc được chữ")));
    }

    [TestMethod] public void DistinguishLowLightAndWashedOutPhoto()
    {
        Assert.IsTrue(DocumentPreflight.Quality(new(1600,1100,27,40,130)).Any(x=>x.Contains("tối")));
        Assert.IsTrue(DocumentPreflight.Quality(new(1600,1100,245,5,1)).Any(x=>x.Contains("trắng")));
        Assert.IsTrue(DocumentPreflight.Quality(new(320,240,140,30,80)).Any(x=>x.Contains("nhỏ")));
    }

    [TestMethod] public void BlurDetectionRequiresMeasurableContrast()
    {
        Assert.AreEqual(0,DocumentPreflight.Quality(new(1280,900,169,51,300)).Length);
        Assert.IsTrue(DocumentPreflight.Quality(new(1280,900,169,51,10)).Any(x=>x.Contains("mờ")));
        Assert.IsFalse(DocumentPreflight.Quality(new(1280,900,169,3,10)).Any(x=>x.Contains("bị mờ")));
        Assert.IsTrue(DocumentPreflight.Quality(new(1280,900,169,3,double.NaN)).Length>0);
    }
}
