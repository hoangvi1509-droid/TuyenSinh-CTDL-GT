using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;

[TestClass]
public class ExperimentLabTests
{
    private static Applicant A(string id,decimal score)=>new(id,"Mẫu","Nhóm A",score,0,0,true);
    private static string[] Ids(Applicant[] a){var ids=new string[a.Length];for(int i=0;i<a.Length;i++)ids[i]=a[i].Id;return ids;}
    [TestMethod] public void QuickHandlesEmptyAndSingleton()
    {Assert.AreEqual(0,ExperimentSort.Quick(Array.Empty<Applicant>(),ApplicantAlgorithms.CompareScore).Length);var a=A("X",8);Assert.AreSame(a,ExperimentSort.Quick(new[]{a},ApplicantAlgorithms.CompareScore)[0]);}
    [TestMethod] public void HeapHandlesEmptyAndSingleton()
    {Assert.AreEqual(0,ExperimentSort.Heap(Array.Empty<Applicant>(),ApplicantAlgorithms.CompareScore).Length);var a=A("X",8);Assert.AreSame(a,ExperimentSort.Heap(new[]{a},ApplicantAlgorithms.CompareScore)[0]);}
    [TestMethod] public void SortsRespectTieAndPreserveSource()
    {
        Applicant[] source=[A("C",7),A("B",8),A("A",8),A("D",1)];
        foreach(var result in new[]{ExperimentSort.Quick(source,ApplicantAlgorithms.CompareScore),ExperimentSort.Heap(source,ApplicantAlgorithms.CompareScore)})
            CollectionAssert.AreEqual(new[]{"A","B","C","D"},Ids(result));
        CollectionAssert.AreEqual(new[]{"C","B","A","D"},Ids(source));
    }
    [TestMethod] public void AllEqualComparatorTerminates()
    {
        var a=ExperimentLab.Generate(new(200,2,3,1,ExperimentScenario.EqualScores));
        Assert.AreEqual(200,ExperimentSort.Quick(a,(_,_)=>0).Length);
        Assert.AreEqual(200,ExperimentSort.Heap(a,(_,_)=>0).Length);
    }
    [TestMethod] public void GeneratedInputIsReproducible()
    {
        var o=new ExperimentOptions(100,10,3,42);var a=ExperimentLab.Generate(o);var b=ExperimentLab.Generate(o);
        CollectionAssert.AreEqual(a,b);Assert.AreEqual(100,a.Length);
    }
    [TestMethod] public void AscendingAndDescendingInputsCorrect()
    {
        foreach(var scenario in new[]{ExperimentScenario.Ascending,ExperimentScenario.Descending})
        {
            var a=ExperimentLab.Generate(new(100,10,3,42,scenario));
            for(int i=1;i<a.Length;i++)Assert.IsTrue(scenario==ExperimentScenario.Ascending?a[i-1].Total<=a[i].Total:a[i-1].Total>=a[i].Total);
        }
    }
    [TestMethod] public void ReportChecksEveryAlgorithmAcrossScenarios()
    {
        foreach(var scenario in Enum.GetValues<ExperimentScenario>())
        {
            var report=ExperimentLab.Run(new(257,25,3,42,scenario));Assert.AreEqual(6,report.Rows.Length);
            foreach(var row in report.Rows){Assert.IsTrue(row.Correct,row.Algorithm);Assert.AreEqual(3,row.SamplesMs.Length);Assert.AreEqual(3,row.SetupSamplesMs.Length);Assert.IsTrue(row.RunMs>=0);Assert.IsTrue(row.SetupMs>=0);Assert.IsTrue(row.Comparisons>=0);if(row.Category=="Tìm kiếm")Assert.AreEqual(13,row.Hits);}
        }
    }
    [TestMethod] public void SingleItemComparisonCounts()
    {
        var report=ExperimentLab.Run(new(1,2,3));
        for(int i=0;i<3;i++)Assert.AreEqual(0L,report.Rows[i].Comparisons);
        Assert.AreEqual(2L,report.Rows[3].Comparisons);Assert.AreEqual(2L,report.Rows[4].Comparisons);
        Assert.AreEqual(0d,report.Rows[3].SetupMs);Assert.AreEqual(1,report.Rows[5].Hits);
    }
    [TestMethod] public void InvalidOptionsRejected()
    {
        foreach(var o in new[]{new ExperimentOptions(0),new ExperimentOptions(20001),new ExperimentOptions(1,501),new ExperimentOptions(1,1,4),new ExperimentOptions(1,1,3,0,(ExperimentScenario)99)})
            Assert.ThrowsException<ArgumentOutOfRangeException>(()=>ExperimentLab.Validate(o));
    }
    [TestMethod] public void CsvContainsAllTrialsAndInvariantDecimals()
    {
        var report=ExperimentLab.Run(new(7,4,3,123));var csv=ExperimentLab.Csv(report);
        Assert.AreEqual(19,csv.Split('\n',StringSplitOptions.RemoveEmptyEntries).Length);StringAssert.Contains(csv,"median_setup_ms,median_run_ms");StringAssert.Contains(csv,"\"Merge Sort\",7,0,3,123,Random,1,");
    }
    [TestMethod] public void ReportMedianIsMiddleSample()
    {
        foreach(var row in ExperimentLab.Run(new(32,8,5)).Rows)
        {int lower=0,greater=0,equal=0;foreach(var v in row.SamplesMs){if(v<row.RunMs)lower++;else if(v>row.RunMs)greater++;else equal++;}Assert.IsTrue(lower<=2&&greater<=2&&equal>0);}
    }
}
