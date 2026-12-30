using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class ReviewBasisTests
{
    [TestMethod]
    public void SavedReferenceUsesSequenceEvenWhenRevisionRepeats()
    {
        var row=new CheckItem("IELTS / Overall","7","6",false);
        var first=new ReviewRound(11,DateTimeOffset.UtcNow,"A",1,FileStatus.NeedsCorrection,"",[row]);
        Assert.AreEqual(11L,ReviewFileRequest.Saved(first,1,row).RoundId!.Value);
        Assert.AreEqual(12L,ReviewFileRequest.Saved(first with {Sequence=12},1,row).RoundId!.Value);
    }

    [TestMethod]
    public async Task ChangedFileKindAndDuplicateReferencesRollBackWithoutConsumingHold()
    {
        string folder=Path.Combine(Path.GetTempPath(),"ts-basis-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(folder,"test.sqlite3"));
            store.Save(new AdmissionWorkspace(),store.LoadOrCreate().Version,true);
            var accounts=new DemoAccounts();
            var portal=new CandidateWorkspace(store,accounts);
            var own=store.CreateCandidateAccess("0900000001").Identity;
            var actor=accounts.OpenCandidateSession(own)!;
            var d=PracticeProfiles.Create(PracticeCase.NgocLinh,own.ApplicantId);
            d.Exam.Declaration=true;
            var a=new Applicant(own.ApplicantId,d.Name,d.Group,8.4m,8.5m,9m,false,
                Registration:new(d.Birth,d.Exam.Years[2].School,own.Phone,d.Priority,d.Exam));
            var otp=new DemoPhoneVerification();
            Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,own.Phone),a.Id,own.Phone));
            var saved=portal.Submit(actor,portal.Load(actor).Version,a,otp,portal.SaveDraft(actor,0,d,null).Tag);
            long v=saved.Version;
            portal.AttachPracticePictures(actor,v,1);
            var officer=accounts.SignIn("canbo","CanBo!Demo22")!;
            var workflow=new StaffReviewWorkflow(store,accounts);
            var token=workflow.Claim(officer,v,a.Id,1).Token;
            var e=workflow.PracticeEvidence(officer,v,token,a.Id,1);
            var evidence=new ReviewDocuments(new(a.Id,a.Name,e.TranscriptBirth,e.Years[2].School,7.5m,8.5m,9m),null,e);
            var issue=DocumentVerifier.Compare(a,evidence).Items.Single(x=>x.FieldId=="year.12.math");
            var reader=new ReviewFiles(store,accounts);
            var request=new ReviewFileRequest(a.Id,1,v,null,issue);
            long id=reader.List(officer,request).Single().Id;
            var pin=await reader.ChooseAsync(officer,request,id,1,null!);
            await Assert.ThrowsExceptionAsync<InvalidOperationException>(()=>reader.ChooseAsync(officer,request,id,2,null!));
            await Assert.ThrowsExceptionAsync<UnauthorizedAccessException>(()=>reader.ChooseAsync(actor,request,id,1,null!));
            Assert.ThrowsException<InvalidOperationException>(()=>workflow.Complete(officer,v,token,a.Id,1,evidence,"",true,[pin,pin]));
            Assert.ThrowsException<InvalidOperationException>(()=>workflow.Complete(officer,v,token,a.Id,1,new(null,null),"",false,[pin]));
            Assert.AreEqual(FileStatus.Pending,store.LoadOrCreate().Workspace.Find(a.Id)!.Status);
            var completed=workflow.Complete(officer,v,token,a.Id,1,evidence,"",true,[pin]);
            var round=completed.Saved.Workspace.ReviewHistory(a.Id).Last();
            Assert.AreEqual(id,reader.SavedBasis(actor,ReviewFileRequest.Saved(round,completed.Saved.Version,issue))!.FileId);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
