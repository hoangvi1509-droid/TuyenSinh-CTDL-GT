using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;
[TestClass]
public class GradeTableOcrTests
{
    private static string W(int x,int y,string text,int confidence=95)=>$"5\t1\t1\t1\t1\t1\t{x}\t{y}\t40\t20\t{confidence}\t{text}\n";
    private static string Header()=>W(400,20,"ĐĐGtx")+W(700,20,"ĐĐGgk")+W(800,20,"ĐĐGck")+W(900,20,"ĐTBmhk");
    private static string Row(int y,string avg="8.4",int confidence=95)=>W(20,y,"1")+W(100,y,"Toán")+W(320,y,"8.0")+W(430,y,"9.0")+W(700,y,"7.8")+W(800,y,"8.8")+(avg==""?"":W(900,y,avg,confidence));
    [TestMethod] public void ReadsOnlyAverageColumn(){var r=GradeTableOcr.ExtractSemesterReport(Header()+Row(100));Assert.AreEqual(1,r.Count);Assert.AreEqual("t1-0",r[0].Key);Assert.AreEqual("8.4",r[0].Value);}
    [TestMethod] public void MissingAverageDoesNotUseFinal(){Assert.AreEqual(0,GradeTableOcr.ExtractSemesterReport(Header()+Row(100,"")).Count);}
    [TestMethod] public void MissingHeaderRejectsTable(){Assert.AreEqual(0,GradeTableOcr.ExtractSemesterReport(Row(100)).Count);}
    [TestMethod] public void LowConfidenceAverageRejected(){Assert.AreEqual(0,GradeTableOcr.ExtractSemesterReport(Header()+Row(100,"8.4",40)).Count);}
    [TestMethod] public void ConflictingAverageRejected(){Assert.AreEqual(0,GradeTableOcr.ExtractSemesterReport(Header()+Row(100)+Row(150,"8.6")).Count);}
    [TestMethod] public void AnnualPipeDoesNotShiftMissingCell(){var r=OcrEvidenceParser.Extract("Toán | 7.0 | | 7.7 | 8.1 | nhận xét","year");Assert.AreEqual(2,r.Count);Assert.AreEqual("t1-0",r[0].Key);Assert.AreEqual("full-0",r[1].Key);Assert.AreEqual("7.7",r[1].Value);}
    [TestMethod] public void AnnualPipeDoesNotUseReassessment(){var r=OcrEvidenceParser.Extract("Toán | 7 | 8 | | 9","year");Assert.AreEqual(2,r.Count);foreach(var s in r)Assert.IsFalse(s.Key.StartsWith("full-"));}
    [TestMethod] public void SyntheticImageTsvRecognized(){var r=GradeTableOcr.ExtractSemesterReport(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bang_HKI_gia_lap.tsv")));Assert.AreEqual(3,r.Count);Assert.AreEqual("8.6",r[0].Value);Assert.AreEqual("8.5",r[1].Value);Assert.AreEqual("8.3",r[2].Value);}
    private static string AnnualHeader()=>W(400,20,"HKI")+W(500,20,"HKII")+W(600,20,"Cảnăm");
    [TestMethod] public void AnnualCoordinatesIgnoreReassessment(){var r=GradeTableOcr.ExtractAnnualTable(AnnualHeader()+W(100,100,"Toán")+W(400,100,"7.0")+W(500,100,"8.0")+W(600,100,"7.7")+W(700,100,"9.9"));Assert.AreEqual(3,r.Count);Assert.AreEqual("full-0",r[2].Key);Assert.AreEqual("7.7",r[2].Value);}
    [TestMethod] public void AnnualCoordinatesKeepMissingColumn(){var r=GradeTableOcr.ExtractAnnualTable(AnnualHeader()+W(100,100,"Toán")+W(400,100,"7.0")+W(600,100,"7.7"));Assert.AreEqual(2,r.Count);Assert.AreEqual("full-0",r[1].Key);}
    [TestMethod] public void AnnualMissingHeaderRejectsTable(){Assert.AreEqual(0,GradeTableOcr.ExtractAnnualTable(W(400,20,"HKI")+W(600,20,"Cảnăm")+W(100,100,"Toán")+W(600,100,"7.7")).Count);}
    [TestMethod] public void SyntheticAnnualImageTsvRecognized(){var r=GradeTableOcr.ExtractAnnualTable(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bang_CaNam_gia_lap.tsv")));Assert.AreEqual(8,r.Count);Assert.AreEqual("7.8",r[2].Value);Assert.AreEqual("full-1",r[4].Key);Assert.AreEqual("7.0",r[4].Value);Assert.AreEqual("8.6",r[7].Value);}
    [TestMethod] public void OldSingleSeparatorStillSupported(){Assert.AreEqual(3,OcrEvidenceParser.Extract("Toán | 7 8 7.7","year").Count);}
}
