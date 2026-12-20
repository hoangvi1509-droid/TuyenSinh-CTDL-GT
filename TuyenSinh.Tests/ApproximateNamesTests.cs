using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;

[TestClass]
public class ApproximateNamesTests
{
    private static Applicant F(string id,string name)=>new(id,name,"Nhóm A",7,8,9,true);
    [TestMethod] public void VietnameseAccentsAndWords()
    {
        var f=F("01","Đỗ   Ngọc Linh");
        Assert.IsTrue(ApproximateNames.Search([f],"do ngoc LINH").Single().FullName);
        Assert.AreEqual(0,ApproximateNames.Search([f],"ngọc li").Single().Edits);
    }
    [TestMethod] public void TransposeInsertDeleteReplace()
    {
        var f=F("01","Trần Ngọc Linh");
        foreach(var q in new[]{"tran ngoc lnih","trran ngoc linh","trn ngoc linh","tran ngac linh"})
            Assert.AreEqual(1,ApproximateNames.Search([f],q).Single().Edits,q);
    }
    [TestMethod] public void RankAndKeepNamesakes()
    {
        var list=ApproximateNames.Search([F("03","Trần Ngọc Minh"),F("02","Trần Ngọc Linh"),F("01","Trần Ngọc Linh")],"tran ngoc linh");
        CollectionAssert.AreEqual(new[]{"01","02","03"},list.Select(x=>x.File.Id).ToArray());
    }
    [TestMethod] public void NoInteriorOrUnboundedMatches()
    {
        foreach(var q in new[]{"","?!","in","anh","thanh mai",new string('a',101)})
            Assert.AreEqual(0,ApproximateNames.Search([F("01","Đỗ Linh")],q).Count);
    }
}
