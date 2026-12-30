using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;
/// <summary>Điểm xét tuyển theo tổ hợp + ưu tiên; Trie/Binary Search được duy trì thay vì dựng lại.</summary>
[TestClass] public class AdmissionScoringTests
{
    private static DemoPhoneVerification Otp(string id,string phone){var v=new DemoPhoneVerification();Assert.IsTrue(v.Confirm(v.Issue(id,phone),id,phone));return v;}
    private static Applicant Form(string id="HS100",string priority=RegistrationRules.FamilyPriority,string group="Nhóm B",Action<Exam2026>? change=null)
    {
        var f=Exam2026.Sample();f.Identity="CC-MAU-"+id;change?.Invoke(f);
        // Điểm và nhóm gửi lên cố tình sai: workspace phải tự tính lại từ phiếu.
        return new(id,"Thí sinh mẫu",group,1,1,1,false,Registration:new("2008-01-01","Trường khác",  "0900000001",priority,f));
    }
    private static ReviewDocuments Docs(Applicant a){var d=a.Registration!;var f=d.Form2026!;return new(new(a.Id,a.Name,d.BirthDate,d.School,0,0,0),null,new ExtendedEvidence{TranscriptName=a.Name,TranscriptBirth=d.BirthDate,TranscriptSex=f.Sex,TranscriptBirthplace=f.Birthplace,TranscriptEthnicity=f.Ethnicity,Years=f.Copy().Years,HasFamilyCertificate=true,HasMeritCertificate=true,FamilyMartyr="M",MeritMartyr="M",Relatives=[new(){Name=a.Name,Birth=d.BirthDate,Relationship="Con"}],RelationshipReviewed=true});}

    [TestMethod] public void ScoreUsesCombinationAverageOfThreeYearsPlusPriority()
    {
        var w=new AdmissionWorkspace();var a=Form();w.SubmitRegistration(a,Otp(a.Id,"0900000001"));
        var saved=w.Find(a.Id)!;
        // Toán (8+8,2+8,4)/3=8,2; Lý 8,5; Hóa 9 → 25,7. Ưu tiên 2 (gia đình liệt sĩ) + 0,25 (KV2), giảm dần: (30−25,7)/7,5×2,25=1,29.
        Assert.AreEqual("A00",saved.Group);Assert.AreEqual(8.2m,saved.Score1);Assert.AreEqual(25.7m,saved.SubjectTotal);
        Assert.AreEqual(1.29m,saved.PriorityBonus);Assert.AreEqual(26.99m,saved.Total);Assert.AreEqual("THPT mô phỏng",saved.Registration!.School);
    }
    [TestMethod] public void CombinationWithMissingSubjectIsNotRankedAsZero()
    {
        var w=new AdmissionWorkspace();var a=Form(change:f=>f.Combination="D01");w.SubmitRegistration(a,Otp(a.Id,"0900000001"));
        Assert.AreEqual("D01",w.Find(a.Id)!.Group);Assert.IsFalse(w.Find(a.Id)!.HasRankingScores);
        Assert.AreEqual(FileStatus.Verified,w.ReviewNext(Docs(w.Find(a.Id)!)).Status);
        Assert.AreEqual(0,w.Rank(Labels.AllGroups,10).Count);Assert.AreEqual(0,w.CountRange(0,30));
    }
    [TestMethod] public void BonusRules()
    {
        var f=Exam2026.Sample();f.PriorityRegion="1";
        Assert.AreEqual(1.75m,AdmissionScoring.Bonus(20,new("2008-01-01","S","0900000001","Ưu tiên B (mẫu)",f)));
        Assert.AreEqual(0m,AdmissionScoring.Bonus(30,new("2008-01-01","S","0900000001",RegistrationRules.FamilyPriority,f)));
        Assert.AreEqual(0.5m,AdmissionScoring.RegionBonus("KV2-NT"));Assert.AreEqual(0m,AdmissionScoring.RegionBonus("lạ"));
        Assert.AreEqual(0m,AdmissionScoring.Bonus(20,null));
    }
    [TestMethod] public void NewSubmissionRejectsUnknownCombinationOrRegion()
    {
        var w=new AdmissionWorkspace();
        var a=Form(change:f=>f.Combination="X99");Assert.ThrowsException<ArgumentException>(()=>w.SubmitRegistration(a,Otp(a.Id,"0900000001")));
        var b=Form(change:f=>f.PriorityRegion="");Assert.ThrowsException<ArgumentException>(()=>w.SubmitRegistration(b,Otp(b.Id,"0900000001")));
        Assert.AreEqual(0,w.All().Count);
    }
    [TestMethod] public void RestoreRecomputesGroupAndScoresOfOldForms()
    {
        var w=new AdmissionWorkspace();var a=Form();w.SubmitRegistration(a,Otp(a.Id,"0900000001"));
        string json=w.SnapshotJson().Replace("\"Group\":\"A00\"","\"Group\":\"Nhóm A\"").Replace("\"Score1\":8.2","\"Score1\":8.4");
        var restored=AdmissionWorkspace.Restore(json);
        Assert.AreEqual("A00",restored.Find(a.Id)!.Group);Assert.AreEqual(8.2m,restored.Find(a.Id)!.Score1);Assert.IsTrue(restored.CheckInvariant());
    }
    [TestMethod] public void TieBreaksOnMainSubjectThenId()
    {
        var w=new AdmissionWorkspace();w.Add(new("B","Mẫu B","A00",9,8,7,true));w.Add(new("A","Mẫu A","A00",8,8,8,true));w.Add(new("C","Mẫu C","A00",9,8,7,true));
        w.ReviewNext();w.ReviewNext();w.ReviewNext();
        var ranked=w.Rank("A00",10);Assert.AreEqual("B",ranked[0].Applicant.Id);Assert.AreEqual("C",ranked[1].Applicant.Id);Assert.AreEqual("A",ranked[2].Applicant.Id);
    }
    [TestMethod] public void TrieSearchIgnoresDiacriticsMatchesGivenNameAndFollowsEdits()
    {
        var w=new AdmissionWorkspace();w.Add(new("A","Nguyễn Văn An","A00",8,8,8,true));w.Add(new("B","Trần Thị Bình","A00",8,8,8,true));w.Add(new("C","An An","A00",8,8,8,true));
        Assert.AreEqual("A",w.SearchPrefix("nguyen")[0].Id);
        var an=w.SearchPrefix("an");Assert.AreEqual(2,an.Count);Assert.AreEqual("A",an[0].Id);Assert.AreEqual("C",an[1].Id);
        Assert.AreEqual("B",w.SearchPrefix("BÌNH")[0].Id);
        w.Edit(new("B","Lê Thị Hoa","A00",8,8,8,true));
        Assert.AreEqual(0,w.SearchPrefix("binh").Count);Assert.AreEqual("B",w.SearchPrefix("hoa")[0].Id);
        w.ReviewNext();Assert.AreEqual(FileStatus.Verified,w.SearchPrefix("nguyen")[0].Status);
        Assert.AreEqual(3,w.SearchPrefix("  ").Count);
    }
    [TestMethod] public void SortedCopiesRefreshAfterChanges()
    {
        var w=new AdmissionWorkspace();w.Add(new("B","Mẫu","A00",8,8,8,true));Assert.IsNull(w.FindBinary("A"));Assert.AreEqual(0,w.CountRange(0,30));
        w.Add(new("A","Mẫu","A00",5,5,5,true));Assert.AreEqual("A",w.FindBinary("a")!.Id);
        w.ReviewNext();Assert.AreEqual(1,w.CountRange(24,24));Assert.AreEqual(FileStatus.Verified,w.FindBinary("B")!.Status);
        w.ReviewNext();Assert.AreEqual(2,w.CountRange(0,30));
        w.Archive("A");Assert.AreEqual(1,w.CountRange(0,30));
    }
}
