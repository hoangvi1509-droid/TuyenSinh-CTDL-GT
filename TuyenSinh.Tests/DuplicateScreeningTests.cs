using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class DuplicateScreeningTests
{
    private static Applicant Sample(string code,string name,string birth="2008-02-03",string school="Trường mẫu")
        =>new(code,name,"Nhóm A",8,8,8,false,Registration:new(birth,school,"0900000001",RegistrationRules.NoPriority));
    private static void Submit(AdmissionWorkspace ws,Applicant a,bool edit=false)
    {
        var otp=new DemoPhoneVerification();var phone=a.Registration!.Phone;
        Assert.IsTrue(otp.Confirm(otp.Issue("Demo@12345",a.Id,phone),a.Id,phone));
        ws.SubmitRegistration(a,otp,edit);
    }
    [TestMethod] public void VietnameseAccentsAndSpacingDoNotHidePossibleDuplicates()
    {
        var a=Sample("A","Đặng Mỹ Linh");
        var b=Sample("B"," dang  my  linh ","2008-02-03","Trường khác");
        Assert.AreEqual(Similarity.SameNameAndBirth,DuplicateScreening.Compare(a,b)!.Value);
        Assert.AreEqual(DuplicateScreening.Compare(a,b),DuplicateScreening.Compare(b,a));
        Assert.IsNull(DuplicateScreening.Compare(a,a));
        Assert.IsNull(DuplicateScreening.Compare(a,b with {Registration=null}));
    }
    [TestMethod] public void SimilarNamesAndTransposedDatesNeedAnIndependentSignal()
    {
        var a=Sample("A","Nguyễn Minh Anh");
        foreach(string name in new[]{"Nguyên Mình An","Nguyễn Minh Ánhh","Nguyễn Minh Ang"})
            Assert.AreEqual(Similarity.NameTypo,DuplicateScreening.Compare(a,Sample("B",name))!.Value);
        Assert.AreEqual(Similarity.SwappedDate,DuplicateScreening.Compare(a,Sample("B",a.Name,"2008-03-02"))!.Value);
        Assert.IsNull(DuplicateScreening.Compare(a,Sample("B",a.Name,"2008-02-04")));
        Assert.IsNull(DuplicateScreening.Compare(a,Sample("B","Nguyễn Minh An",school:"Khác")));
        Assert.IsNull(DuplicateScreening.Compare(a,Sample("B","Lê Văn Nam")));
    }
    [TestMethod] public void DecisionsAreSharedAcrossPairOrderAndTiedToRevisions()
    {
        string dir=Path.Combine(Path.GetTempPath(),"ts-pairs-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(dir,"test.sqlite3"));
            var ws=new AdmissionWorkspace();
            var a=Sample("A","Nguyễn Minh Anh");var b=Sample("B","Nguyen Minh Anh");
            Submit(ws,a);Submit(ws,b);
            var version=store.Save(ws,store.LoadOrCreate().Version,true);
            var accounts=new DemoAccounts();
            var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
            var other=accounts.SignIn("canbo2","CanBo2!Demo22")!;
            var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
            var flow=new StaffReviewWorkflow(store,accounts);var audit=new DuplicateReviews(store,accounts);
            var first=flow.ClaimNext(staff);var second=flow.ClaimNext(other);
            var left=audit.Read(staff,first.Token).Single();var right=audit.Read(other,second.Token).Single();
            Assert.ThrowsException<UnauthorizedAccessException>(()=>audit.Read(staff,null));
            Assert.ThrowsException<InvalidOperationException>(()=>audit.Read(other,first.Token));
            audit.Decide(staff,first.Token,left,DuplicateDecision.Check);
            Assert.ThrowsException<InvalidOperationException>(()=>audit.Decide(other,second.Token,right,DuplicateDecision.Distinct));
            var assigned=audit.Read(admin,null).Single();
            audit.Decide(admin,null,assigned,DuplicateDecision.Distinct);
            Assert.AreEqual(DuplicateDecision.Distinct,audit.Read(other,second.Token).Single().Decision!.Value);
            Assert.AreEqual(0,audit.Read(admin,null).Count);
            Assert.AreEqual(version,store.LoadOrCreate().Version);
            flow.Release(other,second.Token);
            Submit(ws,b,true);store.Save(ws,version);
            Assert.IsNull(audit.Read(staff,first.Token).Single().Decision);
            Assert.ThrowsException<InvalidOperationException>(()=>audit.Decide(staff,first.Token,left,DuplicateDecision.Check));
            CollectionAssert.AreEqual(new[]{"A","B"},store.LoadOrCreate().Workspace.Pending());
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
    [TestMethod] public void SharedBytesAcrossDifferentPeopleRequireHumanReviewAndExpireAfterRevision()
    {
        string dir=Path.Combine(Path.GetTempPath(),"ts-shared-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(dir,"review.sqlite3"));
            var ws=new AdmissionWorkspace();
            var a=Sample("A","Nguyễn An");var b=Sample("B","Trần Bình","2007-04-02");
            Submit(ws,a);Submit(ws,b);
            long version=store.Save(ws,store.LoadOrCreate().Version,true);
            var accounts=new DemoAccounts();
            var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
            var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
            var flow=new StaffReviewWorkflow(store,accounts);
            var audit=new DuplicateReviews(store,accounts);
            var ticket=flow.ClaimNext(staff);
            byte[] original="%PDF-1.4 sample A"u8.ToArray();
            byte[] other="%PDF-1.4 sample B"u8.ToArray();
            store.AddDocument(version,a.Id,1,SqliteWorkspaceStore.Kinds[0],"same.pdf",original);
            store.AddDocument(version,a.Id,1,SqliteWorkspaceStore.Kinds[0],"copy.pdf",original);
            store.AddDocument(version,b.Id,1,SqliteWorkspaceStore.Kinds[0],"same.pdf",other);
            Assert.AreEqual(0,audit.Read(staff,ticket.Token).Count);
            store.AddDocument(version,b.Id,1,SqliteWorkspaceStore.Kinds[7],"renamed.pdf",original);
            var match=audit.Read(staff,ticket.Token).Single();
            Assert.AreEqual(Similarity.SharedDocument,match.Signal);
            Assert.AreEqual("IELTS",match.Shared!.RightKind);
            Assert.AreEqual(0,audit.Read(admin,null).Count);
            store.AddDocument(version,b.Id,1,SqliteWorkspaceStore.Kinds[4],"updated.pdf",original);
            Assert.ThrowsException<InvalidOperationException>(()=>audit.Decide(staff,ticket.Token,match,DuplicateDecision.Check));
            audit.Decide(staff,ticket.Token,audit.Read(staff,ticket.Token).Single(),DuplicateDecision.Check);
            Assert.AreEqual(Similarity.SharedDocument,audit.Read(admin,null).Single().Signal);
            CollectionAssert.AreEqual(new[]{"A","B"},store.LoadOrCreate().Workspace.Pending());
            Submit(ws,b,true);store.Save(ws,version);
            Assert.AreEqual(0,audit.Read(staff,ticket.Token).Count);
            Assert.AreEqual(0,audit.Read(admin,null).Count);
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }

    private static byte[] Cover()=>PracticeProfiles.Pictures(PracticeCase.MinhAnh).First().Bytes;

    private static byte[] Compressed(byte[] original,int quality=75)
    {
        using var image=Image.Load<Rgba32>(original);
        image.Mutate(x=>x.Resize(image.Width/2,image.Height/2));
        using var memory=new MemoryStream();
        image.SaveAsJpeg(memory,new JpegEncoder{Quality=quality});
        return memory.ToArray();
    }

    [TestMethod] public void SimilaritySurvivesResizingAndJpegCompressionInEitherOrder()
    {
        var original=Cover();
        var a=DocumentImage.Read(original)!;
        var b=DocumentImage.Read(Compressed(original))!;
        Assert.AreEqual(a.Width/2,b.Width);
        Assert.IsTrue(a.SimilarTo(b));
        Assert.IsTrue(b.SimilarTo(a));
        Assert.IsFalse(a.SimilarTo(DocumentImage.Read(PracticeProfiles.Pictures(PracticeCase.MinhAnh).Skip(1).First().Bytes)!));
    }

    [TestMethod] public void BlankTinyBrokenAndOversizedImagesAreSkipped()
    {
        foreach(int width in new[]{32,512,10001})
        {
            using var image=new Image<Rgba32>(width,180,new Rgba32(255,255,255));
            if(width!=512)for(int y=0;y<90;y++)for(int x=0;x<width;x++)image[x,y]=new Rgba32(20,20,20);
            using var memory=new MemoryStream();
            image.SaveAsPng(memory);
            Assert.IsNull(DocumentImage.Read(memory.ToArray()));
        }
        Assert.IsNull(DocumentImage.Read(Cover()[..26]));
        Assert.IsNull(DocumentImage.Read(new byte[]{255,216,255}.Concat(new byte[100]).ToArray()));
        Assert.IsNull(DocumentImage.Read("%PDF-1.4"u8.ToArray()));
    }

    [TestMethod] public void LocalPatchDoesNotDisappearInWholePageAverage()
    {
        using var image=new Image<Rgba32>(512,512,new Rgba32(255,255,255));
        for(int y=32;y<100;y++)for(int x=40;x<470;x++)image[x,y]=new Rgba32(10,10,10);
        using var a=new MemoryStream();image.SaveAsPng(a);
        for(int y=192;y<200;y++)for(int x=192;x<200;x++)image[x,y]=new Rgba32(0,0,0);
        using var b=new MemoryStream();image.SaveAsPng(b);
        Assert.IsFalse(DocumentImage.Read(a.ToArray())!.SimilarTo(DocumentImage.Read(b.ToArray())!));
    }

    [TestMethod] public void SimilarImagesRequireCurrentLeaseAndRevisionAndCanBeReferred()
    {
        string dir=Path.Combine(Path.GetTempPath(),"ts-photo-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new SqliteWorkspaceStore(Path.Combine(dir,"review.sqlite3"));
            var ws=new AdmissionWorkspace();
            var a=Sample("A","Nguyễn An");var b=Sample("B","Trần Bình","2007-04-02");
            Submit(ws,a);Submit(ws,b);
            long version=store.Save(ws,store.LoadOrCreate().Version,true);
            var accounts=new DemoAccounts();
            var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
            var other=accounts.SignIn("canbo2","CanBo2!Demo22")!;
            var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
            var flow=new StaffReviewWorkflow(store,accounts);
            var audit=new DuplicateReviews(store,accounts);
            var ticket=flow.ClaimNext(staff);
            var original=Cover();
            long id=store.AddDocument(version,"A",1,SqliteWorkspaceStore.Kinds[0],"original.png",original);
            store.AddDocument(version,"B",1,SqliteWorkspaceStore.Kinds[4],"broken.png",original[..26]);
            Assert.AreEqual(0,audit.Read(staff,ticket.Token).Count);
            long compressed=store.AddDocument(version,"B",1,SqliteWorkspaceStore.Kinds[7],"changed.jpg",Compressed(original));
            var pair=audit.Read(staff,ticket.Token).Single();
            Assert.AreEqual(Similarity.SimilarImage,pair.Signal);
            Assert.AreEqual(id,pair.Shared!.LeftId);Assert.AreEqual(compressed,pair.Shared.RightId);
            Assert.IsNotNull(pair.Shared.Visual);
            Assert.ThrowsException<InvalidOperationException>(()=>audit.Read(other,ticket.Token));
            Assert.AreEqual(0,audit.Read(admin,null).Count);
            audit.Decide(staff,ticket.Token,pair,DuplicateDecision.Check);
            var referral=audit.Read(admin,null).Single();
            Assert.AreEqual(pair.Shared,referral.Shared);
            store.AddDocument(version,"B",1,SqliteWorkspaceStore.Kinds[4],"exact.png",original);
            Assert.ThrowsException<InvalidOperationException>(()=>audit.Decide(admin,null,referral,DuplicateDecision.Resolved));
            var exact=audit.Read(admin,null).Single();
            Assert.IsNull(exact.Shared!.Visual);
            Assert.AreEqual(Similarity.SharedDocument,exact.Signal);
            CollectionAssert.AreEqual(new[]{"A","B"},store.LoadOrCreate().Workspace.Pending());
            Submit(ws,b,true);store.Save(ws,version);
            Assert.AreEqual(0,audit.Read(staff,ticket.Token).Count);
            Assert.AreEqual(0,audit.Read(admin,null).Count);
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
}
