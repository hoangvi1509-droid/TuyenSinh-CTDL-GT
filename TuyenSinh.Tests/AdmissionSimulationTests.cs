using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;

namespace TuyenSinh.Tests;

[TestClass]
public class AdmissionSimulationTests
{
    private static Applicant File(string id,decimal each)=>new(id,"Mẫu","Nhóm A",each,each,each,true,FileStatus.Verified);
    private static AdmissionPlan Plan()=>new(1,new(18,5),false,[new("A","Một",1,24),new("B","Hai",2,19),new("C","Ba",0,0)]);
    private static StudyChoices Pick(string id,params string[] codes)=>new(id,1,1,codes);

    [TestMethod] public void InclusiveThresholdsAndMissingAnnualMarks()
    {
        var rule=Plan().Criteria;
        Assert.IsTrue(rule.Evaluate(File("01",6) with {Score1=5,Score2=7}).Passed);
        Assert.IsFalse(rule.Evaluate(File("02",6) with {Score1=5.99m}).Passed);
        Assert.IsTrue(rule.Evaluate(File("03",9) with {Score2=4.99m}).Explanation.Contains("Vật lí"));
        Assert.IsTrue(new AdmissionCriteria(0,0).Evaluate(File("04",0)).Passed);
        var exam=Exam2026.Sample();
        exam.Years[2].Period=SchoolYear.FirstSemester;
        var missing=File("05",9) with {Registration=new("2008-01-01","Trường","0900000001",RegistrationRules.NoPriority,exam)};
        Assert.IsFalse(new AdmissionCriteria(0,0).Evaluate(missing).Passed);
        Assert.IsNull(missing.RankingTotal);
    }

    [TestMethod] public void RejectInvalidConfigurationAndDuplicates()
    {
        Assert.ThrowsException<ArgumentException>(()=>new AdmissionCriteria(30.01m,5).Validate());
        Assert.ThrowsException<ArgumentException>(()=>new AdmissionCriteria(19,5.001m).Validate());
        Assert.ThrowsException<ArgumentException>(()=>new StudyTrack("A","Test",-1,0).Validate());
        Assert.ThrowsException<ArgumentException>(()=>(Plan() with {Tracks=[Plan().Tracks[0],Plan().Tracks[0]]}).Validate());
        Assert.ThrowsException<ArgumentException>(()=>Plan().CheckChoices(["A","A"]));
        Assert.ThrowsException<ArgumentException>(()=>Plan().CheckChoices(["C"]));
        Assert.ThrowsException<ArgumentException>(()=>Plan().CheckChoices(["X"]));
        Assert.ThrowsException<ArgumentException>(()=>Plan().CheckChoices(["A","B","C","D"]));
        Assert.ThrowsException<ArgumentException>(()=>AdmissionSimulation.Run(Plan(),[File("01",7),File("01",8)],[]));
        Assert.ThrowsException<ArgumentException>(()=>AdmissionSimulation.Run(Plan(),[],[Pick("01","A"),Pick("01","B")]));
    }

    [TestMethod] public void HigherScoreChoosesFirstAndTiesUseId()
    {
        Applicant[] files=[File("04",6),File("02",8),File("01",8),File("03",7),File("05",7)];
        StudyChoices[] choices=[Pick("05","B"),Pick("03","A","C","B"),Pick("01","A","B"),Pick("04","B"),Pick("02","A","B")];
        var run=AdmissionSimulation.Run(Plan(),files,choices);
        Assert.AreEqual(5,run.Qualified);Assert.AreEqual(3,run.Placed);
        Assert.AreEqual("01",run.Rows[0].Id);Assert.AreEqual("A",run.Rows[0].Track);
        Assert.AreEqual("B",run.Rows[1].Track);Assert.IsTrue(run.Rows[1].Explanation.Contains("đủ chỉ tiêu"));
        Assert.AreEqual(3,run.Rows[2].Preference!.Value);Assert.IsTrue(run.Rows[2].Explanation.Contains("dưới sàn"));
        Assert.AreEqual(21m,run.Tracks[1].LastScore!.Value);
        Assert.IsNull(run.Rows[3].Track);Assert.IsNull(run.Rows[4].Track);
        var replay=AdmissionSimulation.Run(Plan(),files.Reverse(),choices.Reverse());
        CollectionAssert.AreEqual(run.Rows,replay.Rows);
        CollectionAssert.AreEqual(run.Tracks,replay.Tracks);
    }

    [TestMethod] public void StaleUnverifiedWithdrawnAndMissingChoicesConsumeNoSeats()
    {
        Applicant[] files=[File("01",10) with {Revision=2},File("02",9) with {Status=FileStatus.Pending},
            File("03",9) with {Status=FileStatus.Archived},File("04",9),File("05",8),File("06",8)];
        var run=AdmissionSimulation.Run(Plan(),files,[Pick("01","A"),Pick("02","A"),Pick("03","A"),Pick("04"),Pick("06","A")]);
        Assert.AreEqual(4,run.Qualified);Assert.AreEqual(1,run.Placed);
        Assert.AreEqual("06",run.Rows.Single(x=>x.Track!=null).Id);
        Assert.IsTrue(run.Rows[0].Explanation.Contains("xác nhận lại"));
        Assert.AreEqual(0,AdmissionSimulation.Run(Plan(),[],[]).Placed);
    }

    [TestMethod] public void AllocationConservesSeatsAcrossManyTies()
    {
        var plan=Plan() with {Tracks=[new("A","Một",117,18),new("B","Hai",150,18)]};
        var files=Enumerable.Range(1,1000).Select(i=>File(i.ToString("D4"),6+i%5)).ToArray();
        var run=AdmissionSimulation.Run(plan,files,files.Select(f=>Pick(f.Id,"A","B")));
        Assert.AreEqual(267,run.Placed);
        Assert.AreEqual(run.Placed,run.Tracks.Sum(t=>t.Filled));
        Assert.AreEqual(run.Placed,run.Rows.Where(r=>r.Track!=null).Select(r=>r.Id).Distinct().Count());
        Assert.IsTrue(run.Tracks.All(t=>t.Filled<=t.Track.Seats));
        Assert.AreEqual(1000,run.Rows.Length);
    }
}
