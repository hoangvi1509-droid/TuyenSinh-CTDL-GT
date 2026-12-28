using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class ReviewFilesTests
{
    private static readonly DateTimeOffset At=new(2026,10,1,9,0,0,TimeSpan.Zero);
    private static CheckItem MathItem()=>new("Lớp 12 / Toán","8.4","7.5",false);
    private static StoredDocument Sample()=>new(7,"A",2,"Học bạ lớp 12","b.png","image/png",4096,At.AddMinutes(-1).ToString("O"));
    private static ReviewRound Round(CheckItem row)=>new(1,At,"A",2,FileStatus.NeedsCorrection,"",[row]);

    [TestMethod]
    public void StableKeysKeepLegacyWireShapeAndHandleRenamedCaptions()
    {
        var fields=ReviewFields.All;
        Assert.AreEqual(fields.Count,fields.Select(x=>x.Id).Distinct().Count());
        foreach(var entry in fields)
        {
            Assert.AreEqual(entry,ReviewFields.Resolve(entry.StorageName));
            Assert.AreEqual(entry,ReviewFields.Resolve(entry.Caption));
            Assert.AreEqual(entry.StorageName,ReviewFields.StorageName(entry.Id));
        }
        const string json="""{"Field":"Học bạ / Nơi sinh","Declared":"X","Evidence":"Y","Matches":false}""";
        var old=JsonSerializer.Deserialize<CheckItem>(json)!;
        Assert.AreEqual("cover.place",old.FieldId);
        Assert.AreNotEqual(old.Field,old.Caption);
        Assert.AreEqual("Bìa học bạ",CorrectionGuide.For(old.Caption).DocumentKind);
        Assert.IsTrue(JsonSerializer.Serialize(old).IndexOf("FieldId",StringComparison.Ordinal)<0);
        var changed=old with {Field=old.Caption,Matches=true};
        var diff=ReviewComparison.Compare(Round(old),"A",[changed]);
        Assert.AreEqual(IssueChange.Resolved,diff.Single().Change);
    }

    [TestMethod]
    public void AllThirtyScoreKeysAndPracticeEvidenceHaveKnownDestinations()
    {
        for(int grade=10;grade<=12;grade++)
            for(int j=0;j<10;j++)
            {
                var row=MathItem() with {Field=$"Lớp {grade} / {Exam2026.Subjects[j]}"};
                Assert.AreEqual($"year.{grade}.{ReviewFields.SubjectKey(j)}",row.FieldId);
                Assert.AreEqual($"Học bạ lớp {grade}",CorrectionGuide.Documents(row).Single());
            }
        Assert.AreEqual("year.12.math",MathItem().FieldId);
        Assert.AreEqual(2,CorrectionGuide.Documents(MathItem() with {Field="Người được ghi công"}).Length);
        Assert.AreEqual(0,CorrectionGuide.Documents(MathItem() with {Field="Không biết"}).Length);
    }

    [TestMethod]
    public void NeverShowDifferentOwnerRevisionOrCategory()
    {
        var item=MathItem();var query=ReviewFileRequest.Saved(Round(item),99,item);
        Assert.IsTrue(ReviewFiles.IsRelated(query,Sample()));
        Assert.IsFalse(ReviewFiles.IsRelated(query,Sample() with {Revision=1}));
        Assert.IsFalse(ReviewFiles.IsRelated(query,Sample() with {Revision=3}));
        Assert.IsFalse(ReviewFiles.IsRelated(query,Sample() with {ApplicantId="B"}));
        Assert.IsFalse(ReviewFiles.IsRelated(query,Sample() with {Kind="Học bạ lớp 11"}));
        Assert.ThrowsException<ArgumentException>(()=>ReviewFileRequest.Saved(Round(item),99,item with {Field="IELTS / Overall"}));
    }

    [TestMethod]
    public void SupplementAfterReviewIsNeverBackdatedIntoEarlierRound()
    {
        var item=MathItem();var query=ReviewFileRequest.Saved(Round(item),99,item);
        var late=Sample() with {UploadedUtc=At.AddMinutes(1).ToString("O")};
        Assert.IsFalse(ReviewFiles.IsRelated(query,late));
        Assert.IsFalse(ReviewFiles.IsRelated(query,Sample() with {UploadedUtc="invalid"}));
        Assert.IsTrue(ReviewFiles.IsRelated(query with {ReviewedAt=At.AddHours(1)},late));
        Assert.IsTrue(ReviewFiles.IsRelated(query with {ReviewedAt=null},late));
        Assert.IsTrue(ReviewFiles.IsRelated(query,Sample() with {UploadedUtc=At.ToOffset(TimeSpan.FromHours(7)).ToString("O")}));
    }

    [TestMethod]
    public void UnknownItemsAndChangedDocumentTypesAreNeverGuessed()
    {
        var unknown=MathItem() with {Field="Lớp 12 / Môn mới"};
        var other=unknown with {Field="Lớp 12 / Môn khác"};
        Assert.IsFalse(ReviewFiles.IsRelated(ReviewFileRequest.Saved(Round(unknown),1,unknown),Sample()));
        var diff=ReviewComparison.Compare(Round(unknown),"A",[other]);
        Assert.AreEqual(2,diff.Count);
        Assert.IsTrue(diff.Any(x=>x.Change==IssueChange.NotRechecked));
        Assert.IsTrue(diff.Any(x=>x.Change==IssueChange.NewIssue));
    }

    [TestMethod]
    public void ReaderEnforcesSessionAndReselectsTheRequestedVersionOnEveryRead()
    {
        string folder=Path.Combine(Path.GetTempPath(),"ts-files-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(folder,"file.sqlite3"));
            var accounts=new DemoAccounts();
            var portal=new CandidateWorkspace(store,accounts);
            var own=store.CreateCandidateAccess("0900000001").Identity;
            var actor=accounts.OpenCandidateSession(own)!;
            var other=accounts.OpenCandidateSession(store.CreateCandidateAccess("0900000002").Identity)!;
            var draft=PracticeProfiles.Create(PracticeCase.MinhAnh,own.ApplicantId);
            draft.Exam.Declaration=true;
            var a=new Applicant(own.ApplicantId,draft.Name,draft.Group,8.4m,8.5m,9m,false,
                Registration:new(draft.Birth,draft.Exam.Years[2].School,own.Phone,draft.Priority,draft.Exam));
            var otp=new DemoPhoneVerification();
            Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,own.Phone),a.Id,own.Phone));
            var saved=portal.Submit(actor,portal.Load(actor).Version,a,otp,portal.SaveDraft(actor,0,draft,null).Tag);
            long version=saved.Version;
            portal.AttachPracticePictures(actor,version,1);
            var picture=PracticeProfiles.Pictures(PracticeCase.MinhAnh).Single(x=>x.Kind=="Học bạ lớp 12");
            long newest=store.AddDocument(version,a.Id,1,picture.Kind,"new.png",picture.Bytes);
            var reader=new ReviewFiles(store,accounts);
            var query=new ReviewFileRequest(a.Id,1,version,DateTimeOffset.UtcNow.AddSeconds(1),MathItem());
            var files=reader.List(actor,query);
            Assert.AreEqual(2,files.Count);
            Assert.AreEqual(newest,files[0].Id);
            Assert.AreEqual("new.png",reader.Read(actor,query,newest).Info.Name);
            var officer=accounts.SignIn("canbo","CanBo!Demo22")!;
            Assert.AreEqual(2,reader.List(officer,query with {ReviewedAt=null}).Count);
            Assert.ThrowsException<UnauthorizedAccessException>(()=>reader.List(actor,query with {ReviewedAt=null}));
            Assert.ThrowsException<UnauthorizedAccessException>(()=>reader.List(other,query));
            Assert.ThrowsException<UnauthorizedAccessException>(()=>reader.Read(other,query,newest));
            Assert.ThrowsException<InvalidOperationException>(()=>reader.Read(actor,query with {Revision=2},newest));
            Assert.ThrowsException<InvalidOperationException>(()=>reader.Read(actor,query with {Version=version-1},newest));
            long unrelated=store.Documents(version,a.Id).Single(x=>x.Kind=="IELTS").Id;
            Assert.ThrowsException<InvalidOperationException>(()=>reader.Read(actor,query,unrelated));
            accounts.Revoke(actor);
            Assert.ThrowsException<UnauthorizedAccessException>(()=>reader.Read(actor,query,newest));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
