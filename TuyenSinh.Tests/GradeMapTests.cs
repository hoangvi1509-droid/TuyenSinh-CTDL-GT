using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;

namespace TuyenSinh.Tests;

[TestClass]
public class GradeMapTests
{
    private const string Size="1\t1\t0\t0\t0\t0\t0\t0\t900\t600\t-1\t\n";
    private static string Word(int x,int y,string value)
        =>$"5\t1\t1\t1\t1\t1\t{x}\t{y}\t40\t20\t92\t{value}\n";
    private static string Data=>Word(400,20,"HKI")+Word(500,20,"HKII")+Word(600,20,"Cảnăm")+
        Word(100,90,"Toán")+Word(400,90,"7.1")+Word(500,90,"8.3")+Word(600,90,"7.9");

    [TestMethod] public void OnlyDeclaredDifferencesOnSameColumn()
    {
        var row=new SchoolYear();row.Term1Marks[0]=7.1m;row.Marks[0]=0m;
        var map=GradeMap.Compare(Size+Data,row)!;
        Assert.AreEqual(2,map.Compared);
        var diff=map.Differences.Single();
        Assert.AreEqual(0m,diff.Declared);Assert.AreEqual(600,diff.Cell.X);
        Assert.AreEqual(7.9m,diff.Cell.Mark);
        row.Period=SchoolYear.FirstSemester;
        Assert.AreEqual(0,GradeMap.Compare(Size+Data,row)!.Differences.Count);
    }

    [TestMethod] public void NoGeometryWhenPageIsAmbiguousOrOutOfBounds()
    {
        var year=new SchoolYear();year.Marks[0]=1m;
        Assert.IsNull(GradeMap.Compare(Data,year));
        Assert.IsNull(GradeMap.Compare(Size+Data+Size,year));
        Assert.IsNull(GradeMap.Compare(Size.Replace("900","450")+Data,year));
        Assert.AreEqual(0,GradeMap.Compare(Size+Data,new SchoolYear())!.Compared);
    }
}
