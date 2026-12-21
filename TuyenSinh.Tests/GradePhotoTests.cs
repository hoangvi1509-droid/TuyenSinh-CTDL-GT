using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;

namespace TuyenSinh.Tests;

[TestClass]
public class GradePhotoTests
{
    private static string Word(int x,int y,string value,int conf=90)
        =>$"5\t1\t1\t1\t1\t1\t{x}\t{y}\t40\t20\t{conf}\t{value}\n";
    private static string Header=>Word(400,20,"HKI")+Word(500,20,"HKII")+Word(600,20,"Cảnăm");
    private static string Row(int y,string value,int confidence=90)=>Word(100,y,"Toán")+Word(400,y,"9.0")+Word(500,y,"8.1")+Word(600,y,value,confidence)+Word(700,y,"9.9");

    [TestMethod] public void AnnualScoreCarriesItsOriginalWordPosition()
    {
        var cell=GradeTableOcr.AnnualCells(Header+Row(100,"8,4")).Single();
        Assert.AreEqual(0,cell.Subject);Assert.AreEqual(8.4m,cell.Mark);
        Assert.AreEqual(600,cell.X);Assert.AreEqual(100,cell.Y);
        Assert.AreEqual(40,cell.Width);Assert.AreEqual(20,cell.Height);
        var tsv=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bang_CaNam_gia_lap.tsv"));
        var cells=GradeTableOcr.AnnualCells(tsv);
        Assert.AreEqual(3,cells.Count);Assert.AreEqual(7.8m,cells.Single(x=>x.Subject==0).Mark);
    }
    [TestMethod] public void NoGuessForAmbiguousOrMissingAnnualScore()
    {
        foreach(string tsv in new[]{Header+Row(100,"7.7",39),Header+Row(100,""),Row(100,"8"),Header+Row(100,"11"),
            Header+Row(100,"7.7")+Row(150,"7.8"),Header+Row(100,"7.45")})
            Assert.AreEqual(0,GradeTableOcr.AnnualCells(tsv).Count);
    }
    [TestMethod] public void ApplyAndUndoAreAtomicAndProtectManualCorrections()
    {
        var y=Exam2026.Sample().Years[2];var initial=(decimal?[])y.Marks.Clone();
        MarkChange[] edits=[new(0,y.Marks[0],7.8m),new(4,y.Marks[4],8.1m)];
        MarkChange.Apply(y,edits);Assert.AreEqual(7.8m,y.Marks[0]!.Value);
        MarkChange.Apply(y,edits,true);CollectionAssert.AreEqual(initial,y.Marks);
        y.Marks[4]=9;
        Assert.ThrowsException<InvalidOperationException>(()=>MarkChange.Apply(y,edits));
        Assert.AreEqual(initial[0],y.Marks[0]);
        y.Marks[4]=initial[4];MarkChange.Apply(y,edits);y.Marks[4]=7.7m;
        Assert.ThrowsException<InvalidOperationException>(()=>MarkChange.Apply(y,edits,true));
        Assert.AreEqual(7.8m,y.Marks[0]!.Value);
        y.Period=SchoolYear.FirstSemester;
        Assert.ThrowsException<InvalidOperationException>(()=>MarkChange.Apply(y,[new(0,7.8m,10m)]));
    }
}
