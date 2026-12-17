using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;
namespace TuyenSinh.Tests;
[TestClass]
public class PortalChecklistTests
{
    private static Applicant Sample(string priority=RegistrationRules.NoPriority,string certificate="Không khai",string period=SchoolYear.FullYear)
    {
        var f=Exam2026.Sample();f.LanguageCertificate=certificate;f.Years[2].Period=period;
        return new Applicant("HS-TS01","Mẫu","Nhóm A",8,8,8,false,Registration:new("2008-01-01","THPT mẫu","0900000001",priority,f)){Revision=2};
    }
    private static StoredDocument Doc(string kind,int revision,string id="HS-TS01",long key=1)=>new(key,id,revision,kind,"sample.png","image/png",100,"2026-01-01");
    [TestMethod] public void BasicChecklistHasFourSchoolDocuments(){var rows=PortalChecklist.Build(Sample(),Array.Empty<StoredDocument>());Assert.AreEqual(4,rows.Count);Assert.AreEqual(0,PortalChecklist.CurrentCount(rows));}
    [TestMethod] public void FamilyAndIeltsAddsFourKinds(){var rows=PortalChecklist.Build(Sample(RegistrationRules.FamilyPriority,"IELTS"),Array.Empty<StoredDocument>());Assert.AreEqual(8,rows.Count);Assert.IsTrue(rows.Exists(x=>x.Kind=="IELTS"));Assert.IsTrue(rows.Exists(x=>x.Kind=="Danh sách thân nhân"));}
    [TestMethod] public void OlderAndForeignRecordsDoNotCount(){var rows=PortalChecklist.Build(Sample(),new[]{Doc("Bìa học bạ",1),Doc("Bìa học bạ",2,"HS-TS02",2),Doc("Học bạ lớp 11",3,key:3)});Assert.IsTrue(rows[0].HasOlder);Assert.IsFalse(rows[0].HasCurrent);Assert.AreEqual(0,PortalChecklist.CurrentCount(rows));}
    [TestMethod] public void MultipleFilesCountOncePerKind(){var rows=PortalChecklist.Build(Sample(),new[]{Doc("Bìa học bạ",2),Doc("Bìa học bạ",2,key:2),Doc("Học bạ lớp 10",2,key:3)});Assert.AreEqual(2,PortalChecklist.CurrentCount(rows));}
    [TestMethod] public void IncompleteYearIsExplicitAndOtherKindNotDuplicated(){var rows=PortalChecklist.Build(Sample("Ưu tiên A (mẫu)","Khác",SchoolYear.FirstSemester),Array.Empty<StoredDocument>());Assert.AreEqual(5,rows.Count);Assert.IsTrue(rows[3].Note.Contains("HK I"));}
}
