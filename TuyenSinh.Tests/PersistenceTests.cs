using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Data.Sqlite;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
[TestClass]
public class PersistenceTests
{
    private string dir = "";
    private string Db => Path.Combine(dir,"test.sqlite3");
    private SqliteWorkspaceStore Store() => new(Db);
    [TestInitialize] public void Setup(){dir=Path.Combine(Path.GetTempPath(),"ts-v21-test-"+Guid.NewGuid().ToString("N"));}
    [TestCleanup] public void Cleanup(){SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    private static Applicant Simple(string id)=>new(id,"Thí sinh mẫu","Nhóm A",8,8,8,true);
    private static Applicant Detailed(string id){var f=Exam2026.Sample();return new(id,"Thí sinh mẫu","Nhóm A",f.Years[2].Marks[0]!.Value,8.5m,9,false,Registration:new("2008-01-01",f.Years[2].School,"0900000001",RegistrationRules.NoPriority,f));}
    private static DemoPhoneVerification Verified(string id){var v=new DemoPhoneVerification();var otp=v.Issue("Demo@12345",id,"0900000001");Assert.IsTrue(v.Confirm(otp,id,"0900000001"));return v;}
    private static byte[] Pdf()=>System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n% synthetic header for storage test only\n");
    [TestMethod] public void RestoreKeepsFifoAuditAndReviewRounds()
    {
        var w=AdmissionWorkspace.Sample();w.Add(Simple("EXTRA"));w.Edit(Simple("HS019"));
        var restored=AdmissionWorkspace.Restore(w.SnapshotJson());
        CollectionAssert.AreEqual(w.Pending(),restored.Pending());Assert.AreEqual(w.Logs().Count,restored.Logs().Count);Assert.AreEqual(w.ReviewHistory().Count,restored.ReviewHistory().Count);Assert.AreEqual(2,restored.Find("HS019")!.Revision);Assert.IsTrue(restored.CheckInvariant());
    }
    [TestMethod] public void RestoreRejectsDuplicateQueue()
    {
        var w=new AdmissionWorkspace();w.Add(Simple("A"));
        var json=w.SnapshotJson().Replace("\"Pending\":[\"A\"]","\"Pending\":[\"A\",\"A\"]");
        Assert.ThrowsException<InvalidDataException>(()=>AdmissionWorkspace.Restore(json));
    }
    [TestMethod] public void DetailedFormAndFailedReviewSurviveRestart()
    {
        var s=Store();var initial=s.LoadOrCreate();var w=new AdmissionWorkspace();var a=Detailed("A");w.SubmitRegistration(a,Verified("A"));w.ReviewNext(new ReviewDocuments(null,null),"Thiếu giấy tờ");w.ResubmitEvidence("A","Bổ sung mẫu");long v=s.Save(w,initial.Version,true);
        var result=Store().LoadOrCreate();Assert.AreEqual(v,result.Version);Assert.AreEqual("CC-MAU-037",result.Workspace.Find("A")!.Registration!.Form2026!.Identity);Assert.AreEqual(1,result.Workspace.ReviewHistory("A").Count);CollectionAssert.AreEqual(new[]{"A"},result.Workspace.Pending());Assert.IsTrue(result.Workspace.CheckInvariant());
    }
    [TestMethod] public void ConflictDoesNotOverwriteNewerState()
    {
        var s=Store();var a=s.LoadOrCreate();var b=s.LoadOrCreate();a.Workspace.Add(Simple("NEW"));s.Save(a.Workspace,a.Version);b.Workspace.Add(Simple("STALE"));
        Assert.ThrowsException<InvalidOperationException>(()=>s.Save(b.Workspace,b.Version));var w=s.LoadOrCreate().Workspace;Assert.IsNotNull(w.Find("NEW"));Assert.IsNull(w.Find("STALE"));
    }
    [TestMethod] public void DocumentAndOcrRoundTripAndRevisionHistory()
    {
        var s=Store();var a=s.LoadOrCreate();var w=new AdmissionWorkspace();w.Add(Simple("A"));w.Add(Simple("B"));long v=s.Save(w,a.Version,true);
        long doc=s.AddDocument(v,"A",1,SqliteWorkspaceStore.Kinds[0],"sample.pdf",Pdf());s.SaveOcr(v,"A",doc,1,new LocalOcrResult("Mẫu OCR","TSV"));
        w.Edit(Simple("A"));v=s.Save(w,v);var fresh=Store();var state=fresh.LoadOrCreate();Assert.AreEqual(v,state.Version);Assert.AreEqual(2,state.Workspace.Find("A")!.Revision);Assert.AreEqual(1,fresh.Documents(v,"A")[0].Revision);CollectionAssert.AreEqual(Pdf(),fresh.GetDocument(v,"A",doc).Data);Assert.AreEqual("Mẫu OCR",fresh.GetOcr(v,"A",doc,1)!.Text);Assert.IsNull(fresh.GetOcr(v,"A",doc,2));Assert.ThrowsException<InvalidOperationException>(()=>fresh.GetDocument(v,"B",doc));
    }
    [TestMethod] public void InvalidUploadAndOldRevisionAreRejected()
    {
        var s=Store();var state=s.LoadOrCreate();var w=new AdmissionWorkspace();w.Add(Simple("A"));w.Edit(Simple("A"));long v=s.Save(w,state.Version,true);
        Assert.ThrowsException<ArgumentException>(()=>s.AddDocument(v,"A",2,SqliteWorkspaceStore.Kinds[0],"bad.pdf",[1,2,3]));Assert.ThrowsException<InvalidOperationException>(()=>s.AddDocument(v,"A",1,SqliteWorkspaceStore.Kinds[0],"sample.pdf",Pdf()));Assert.AreEqual(0,s.Documents(v,"A").Count);
    }
    [TestMethod] public void ResetDeletesAttachmentsAndOcrAtomically()
    {
        var s=Store();var state=s.LoadOrCreate();var w=new AdmissionWorkspace();w.Add(Simple("A"));long v=s.Save(w,state.Version,true);long doc=s.AddDocument(v,"A",1,SqliteWorkspaceStore.Kinds[0],"sample.pdf",Pdf());s.SaveOcr(v,"A",doc,1,new LocalOcrResult("Mẫu",""));
        Assert.ThrowsException<InvalidOperationException>(()=>s.Save(new AdmissionWorkspace(),state.Version,true));Assert.AreEqual(1,s.Documents(v,"A").Count);
        v=s.Save(new AdmissionWorkspace(),v,true);var next=s.LoadOrCreate();Assert.AreEqual(v,next.Version);Assert.AreEqual(0,next.Workspace.All().Count);next.Workspace.Add(Simple("A"));v=s.Save(next.Workspace,v);Assert.AreEqual(0,s.Documents(v,"A").Count);
        using var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Db}.ToString());c.Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT count(*) FROM ocr_results";Assert.AreEqual(0L,(long)cmd.ExecuteScalar()!);
    }
}
