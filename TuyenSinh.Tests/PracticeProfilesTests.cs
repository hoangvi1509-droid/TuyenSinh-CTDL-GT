using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class PracticeProfilesTests
{
    [TestMethod]
    public void ProfilesRequireExplicitDeclarationAndKeepThirtyMarks()
    {
        foreach(var sample in Enum.GetValues<PracticeCase>())
        {
            var draft=PracticeProfiles.Create(sample,"WEB-TEST");
            var needs=CandidateFormChecklist.Inspect(draft,"0900000001").Where(x=>x.BlocksReview).ToArray();
            Assert.AreEqual(1,needs.Length);
            Assert.AreEqual("Xác nhận thông tin khai báo mô phỏng",needs[0].Field);
            Assert.AreEqual(30,draft.Exam.Years.Sum(y=>y.Marks.Count(v=>v.HasValue)));
            draft.Exam.Declaration=true;
            Assert.AreEqual(0,CandidateFormChecklist.Inspect(draft,"0900000001").Count);
            draft.Exam.Validate();
        }
    }

    [TestMethod]
    public void PicturesMatchKindsAndDeliberateOmission()
    {
        foreach(var sample in Enum.GetValues<PracticeCase>())
        {
            var pictures=PracticeProfiles.Pictures(sample).ToList();
            Assert.AreEqual(sample==PracticeCase.MinhAnh?8:7,pictures.Count);
            Assert.AreEqual(pictures.Count,pictures.Select(x=>x.Kind).Distinct().Count());
            Assert.AreEqual(sample==PracticeCase.MinhAnh,pictures.Any(x=>x.Kind=="Chứng nhận gia đình liệt sĩ"));
            foreach(var p in pictures)
            {
                Assert.AreEqual("image/png",SqliteWorkspaceStore.MimeFor(p.Name,p.Bytes));
                Assert.IsTrue(p.Bytes.Length<SqliteWorkspaceStore.MaxDocumentBytes);
            }
        }
    }

    [TestMethod]
    public void EachDraftOwnsItsScoresAndSessionNumber()
    {
        var d=PracticeProfiles.Create(PracticeCase.NgocLinh,"WEB-ONE");
        d.Exam.Years[2].Marks[0]=1m;
        var next=PracticeProfiles.Create(PracticeCase.NgocLinh,"WEB-TWO");
        Assert.AreEqual(8.4m,next.Exam.Years[2].Marks[0]!.Value);
        Assert.AreNotEqual(d.Exam.ExamNumber,next.Exam.ExamNumber);
        Assert.AreEqual(7m,next.Exam.IeltsBand!.Value);
    }

    [TestMethod]
    public void PracticePicturesAreScopedAndDoNotReplaceManualUploads()
    {
        string folder=Path.Combine(Path.GetTempPath(),"ts-practice-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(folder,"practice.sqlite3"));
            var accounts=new DemoAccounts();
            var portal=new CandidateWorkspace(store,accounts);
            var own=store.CreateCandidateAccess("0900000002").Identity;
            var actor=accounts.OpenCandidateSession(own)!;
            var d=PracticeProfiles.Create(PracticeCase.NgocLinh,own.ApplicantId);
            d.Exam.Declaration=true;
            var candidate=new Applicant(own.ApplicantId,d.Name,d.Group,8.4m,8.5m,9m,false,
                Registration:new(d.Birth,d.Exam.Years[2].School,own.Phone,d.Priority,d.Exam));
            var otp=new DemoPhoneVerification();
            Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",candidate.Id,own.Phone),candidate.Id,own.Phone));
            var saved=portal.Submit(actor,portal.Load(actor).Version,candidate,otp,portal.SaveDraft(actor,0,d,null).Tag);
            int revision=saved.Applicant!.Revision;
            var cover=PracticeProfiles.Pictures(PracticeCase.NgocLinh).First();
            store.AddDocument(saved.Version,candidate.Id,revision,cover.Kind,"manual.png",cover.Bytes);
            Assert.ThrowsException<InvalidOperationException>(()=>portal.AttachPracticePictures(actor,saved.Version,revision+1));
            Assert.ThrowsException<InvalidOperationException>(()=>portal.AttachPracticePictures(actor,saved.Version-1,revision));
            Assert.ThrowsException<UnauthorizedAccessException>(()=>portal.AttachPracticePictures(accounts.SignIn("canbo","CanBo!Demo22")!,saved.Version,revision));
            Assert.AreEqual(6,portal.AttachPracticePictures(actor,saved.Version,revision));
            Assert.AreEqual(0,portal.AttachPracticePictures(actor,saved.Version,revision));
            var docs=store.Documents(saved.Version,candidate.Id);
            Assert.AreEqual(7,docs.Count);
            Assert.AreEqual("manual.png",docs.Single(x=>x.Kind==cover.Kind).Name);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
