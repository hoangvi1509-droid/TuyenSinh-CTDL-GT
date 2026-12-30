using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class IntakeReportTests
{
    private static AdmissionWorkspace Rechecked()
    {
        var ws=new AdmissionWorkspace();
        var first=new Applicant("A-1","Tên bí mật","Nhóm A",7,8,9,false);
        ws.Add(first);ws.ReviewNext(note:"Ghi chú riêng");
        ws.Edit(first with {HasDocuments=true});ws.ReviewNext();
        ws.Add(new Applicant("B-2","Mẫu B","Nhóm B",7,7,8,true));
        return ws;
    }

    [TestMethod]
    public void CountingDistinguishesCasesRoundsAndResolvedIssues()
    {
        var now=DateTimeOffset.UtcNow;
        var intake=new Intake(0,"Đợt thử",now,now.AddDays(1),true,1);
        var empty=IntakeReport.Calculate(intake,new(1,new()),now);
        Assert.AreEqual(0,empty.Rechecks);
        Assert.AreEqual(0,empty.Issues.Count);
        var r=IntakeReport.Calculate(intake,new(2,Rechecked()),now);
        Assert.AreEqual(2,r.Total);
        Assert.AreEqual(2,r.Reviews);
        Assert.AreEqual(1,r.UniqueReviewed);
        Assert.AreEqual(1,r.Rechecks);
        Assert.AreEqual(1,r.Count(FileStatus.Pending));
        Assert.AreEqual(1,r.Count(FileStatus.Verified));
        Assert.AreEqual(0,r.Count(FileStatus.NeedsCorrection));
        Assert.AreEqual(1,r.Issues.Single().Count);
        Assert.AreEqual(0,r.Applications.Single(x=>x.Code=="A-1").LatestIssues!.Value);
        Assert.IsNull(r.Applications.Single(x=>x.Code=="B-2").LatestIssues);
    }

    [TestMethod]
    public void ReportsRequireCorrectRoleIntakeAndCurrentVersions()
    {
        WithStore((store,accounts)=>{
            var reports=new IntakeReports(store,accounts);
            var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
            var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
            var report=reports.Read(staff);
            Assert.ThrowsException<UnauthorizedAccessException>(()=>reports.Export(staff,report.Version,report.Intake.Revision));
            var other=accounts.SignIn("admin","QuanTri!Demo22",1)!;
            Assert.ThrowsException<UnauthorizedAccessException>(()=>reports.Read(other));
            var own=store.CreateCandidateAccess("0900000001");
            var candidate=accounts.OpenCandidateSession(own.Identity)!;
            Assert.ThrowsException<UnauthorizedAccessException>(()=>reports.Read(candidate));
            Assert.ThrowsException<InvalidOperationException>(()=>reports.Export(admin,report.Version,report.Intake.Revision+1));
            store.Save(new AdmissionWorkspace(),report.Version,true);
            Assert.ThrowsException<InvalidOperationException>(()=>reports.Export(admin,report.Version,report.Intake.Revision));
        });
    }

    [TestMethod]
    public void ExcelUsesNumericCountsLiteralTitlesAndNoPrivateFields()
    {
        WithStore((store,accounts)=>{
            var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
            var directory=new IntakeDirectory(store,accounts);
            var intake=directory.Save(admin,store.CurrentIntake() with {Name="=1+1 & <A>"});
            var reports=new IntakeReports(store,accounts);
            var r=reports.Read(admin);
            var bytes=reports.Export(admin,r.Version,intake.Revision);
            using var zip=new ZipArchive(new MemoryStream(bytes));
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XDocument Read(string path){using var file=zip.GetEntry(path)!.Open();return XDocument.Load(file);}
            Assert.AreEqual(3,Read("xl/workbook.xml").Descendants(ns+"sheet").Count());
            var summary=Read("xl/worksheets/sheet1.xml");
            Assert.AreEqual(intake.Name,summary.Descendants(ns+"c").Single(c=>(string?)c.Attribute("r")=="B2").Value);
            var count=summary.Descendants(ns+"c").Single(c=>(string?)c.Attribute("r")=="B5");
            Assert.AreEqual("n",(string?)count.Attribute("t"));Assert.AreEqual("2",count.Value);
            foreach(var entry in zip.Entries)
            {
                var doc=Read(entry.FullName);
                Assert.IsFalse(doc.Descendants(ns+"f").Any());
                Assert.IsFalse(doc.ToString().Contains("Tên bí mật")||doc.ToString().Contains("Ghi chú riêng"));
            }
        });
    }

    private static void WithStore(Action<SqliteWorkspaceStore,DemoAccounts> test)
    {
        string folder=Path.Combine(Path.GetTempPath(),"ts-report-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(folder,"test.sqlite3"));
            store.Save(Rechecked(),store.LoadOrCreate().Version,true);
            test(store,new());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
