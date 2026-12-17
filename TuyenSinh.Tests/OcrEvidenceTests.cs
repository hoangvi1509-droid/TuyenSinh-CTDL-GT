using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;
[TestClass]
public class OcrEvidenceTests
{
    [TestMethod] public void CoverReadsExplicitLabels(){var r=OcrEvidenceParser.Extract("Họ và tên: Thí sinh mẫu\nNgày sinh: 01/02/2008\nGiới tính: Nữ","cover");Assert.AreEqual(3,r.Count);Assert.AreEqual("2008-02-01",r[1].Value);}
    [TestMethod] public void ThreeColumnsAreSeparated(){var r=OcrEvidenceParser.Extract("Toán 7,0 8.0 7.7","year");Assert.AreEqual(3,r.Count);Assert.AreEqual("full-0",r[2].Key);Assert.AreEqual("7.7",r[2].Value);}
    [TestMethod] public void SemesterNeverProducesAnnualScore(){var r=OcrEvidenceParser.Extract("Toán 8.4","term1");Assert.AreEqual(1,r.Count);Assert.AreEqual("t1-0",r[0].Key);}
    [TestMethod] public void RejectAmbiguousRows(){Assert.AreEqual(0,OcrEvidenceParser.Extract("Toán 8 9 10 8.7\nHóa học\nSinh học 11 8 9","year").Count);}
    [TestMethod] public void ConflictingValuesNotSuggested(){Assert.AreEqual(0,OcrEvidenceParser.Extract("Ngày sinh: 01/02/2008\nNgày sinh: 02/02/2008","cover").Count);}
    [TestMethod] public void IeltsBandMustBeValid(){Assert.AreEqual(0,OcrEvidenceParser.Extract("Overall Band Score: 9.5","ielts").Count);Assert.AreEqual("4.5",OcrEvidenceParser.Extract("Overall Band Score: 4.5","ielts")[0].Value);}
}
