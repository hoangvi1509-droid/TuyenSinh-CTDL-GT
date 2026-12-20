using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class ReviewComparisonTests
{
    private static CheckItem Row(string field,bool match=false)=>new(field,"8.4",match?"8.4":"7.5",match);
    private static ReviewRound Round(params CheckItem[] items)=>new(1,DateTimeOffset.UtcNow,"A",1,FileStatus.NeedsCorrection,"",items);

    [TestMethod]
    public void ComparisonMatchesByFieldAndNeverCallsAnOmittedRowResolved()
    {
        var old=Round(Row("Toán"),Row("Ngày sinh"),Row("IELTS"),Row("Giấy tờ",true),Row("Cũ"));
        var now=new[]{Row("IELTS",true),Row("Ngày sinh"),Row("Toán",true),Row("Giấy tờ"),Row("Mới")};
        var delta=ReviewComparison.Compare(old,"A",now);
        Assert.AreEqual(2,delta.Count(x=>x.Change==IssueChange.Resolved));
        Assert.AreEqual(1,delta.Count(x=>x.Change==IssueChange.StillOpen));
        Assert.AreEqual(2,delta.Count(x=>x.Change==IssueChange.NewIssue));
        Assert.AreEqual("Cũ",delta.Single(x=>x.Change==IssueChange.NotRechecked).Field);
        Assert.AreEqual("7.5",delta.Single(x=>x.Field=="Toán").Before!.Evidence);
        Assert.AreEqual("8.4",delta.Single(x=>x.Field=="Toán").Now!.Evidence);
        Assert.AreEqual(4,old.IssueCount);
    }

    [TestMethod]
    public void DifferentApplicantsCannotBeCompared()
    {
        Assert.ThrowsException<ArgumentException>(()=>ReviewComparison.Compare(Round(Row("Điểm")),"B",[Row("Điểm",true)]));
        Assert.AreEqual(0,ReviewComparison.Compare(Round(Row("Điểm",true)),"A",[Row("Điểm",true)]).Count);
    }

    [TestMethod]
    public void RequestsDoNotDuplicateOrOverwriteExistingNotes()
    {
        var issue=Row("Lớp 12 / Toán");
        var note=ReviewComparison.AppendRequest("Xin kiểm tra bản gốc.",issue,"Kiểm tra phiếu");
        Assert.AreEqual("Xin kiểm tra bản gốc.\nKiểm tra phiếu – Lớp 12 / Toán.",note);
        Assert.AreEqual(note,ReviewComparison.AppendRequest(note,issue,"Kiểm tra phiếu"));
        Assert.IsFalse(note.Contains("7.5"));
    }

    [TestMethod]
    public void RequestRejectsOverflowMatchedItemsAndUnsupportedActions()
    {
        Assert.ThrowsException<ArgumentException>(()=>ReviewComparison.AppendRequest(new string('A',500),Row("Toán"),"Xác minh thêm"));
        Assert.ThrowsException<ArgumentException>(()=>ReviewComparison.AppendRequest("",Row("Toán",true),"Bổ sung tệp"));
        Assert.ThrowsException<ArgumentException>(()=>ReviewComparison.AppendRequest("",Row("Toán"),"Không rõ"));
    }
}
