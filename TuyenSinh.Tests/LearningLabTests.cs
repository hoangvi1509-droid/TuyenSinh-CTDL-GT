using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;

[TestClass]
public class LearningLabTests
{
    private static LabFrame Final(LabRun run) => run.Frames[^1];
    private static string[] Keys(LabFrame frame)
    { var values = new string[frame.Cells.Length]; for(int i=0;i<values.Length;i++)values[i]=frame.Cells[i].Label;return values; }
    [TestMethod] public void AllTenDefaultTopicsHaveFrames()
    {
        Assert.AreEqual(10,LearningLab.Topics.Length);
        foreach(var topic in LearningLab.Topics){var run=LearningLab.Run(topic.Id,topic.DefaultInput);Assert.IsTrue(run.Frames.Length>=2,topic.Id);Assert.IsFalse(string.IsNullOrWhiteSpace(run.Result),topic.Id);}
    }
    [TestMethod] public void ListPreservesOrderAndSnapshots()
    {
        var run=LearningLab.Run("list","12,7,25");
        CollectionAssert.AreEqual(new[]{"HS12","HS07","HS25"},Keys(Final(run)));
        CollectionAssert.AreEqual(new[]{"HS12"},Keys(run.Frames[1]));
        Assert.IsTrue(run.Result.Contains("3 lượt"));
    }
    [TestMethod] public void QueueWrapsResizesAndDrainsInFifoOrder()
    {
        var run=LearningLab.Run("queue","1,2,3,4,5,6");
        Assert.IsTrue(run.Frames.Any(f=>f.Explanation.Contains("head=1")&&f.Explanation.Contains("count=4/4")));
        Assert.IsTrue(run.Frames.Any(f=>f.Explanation.Contains("mở rộng")));
        Assert.AreEqual("Thứ tự lấy ra: HS01 → HS02 → HS03 → HS04 → HS05 → HS06. FIFO được bảo toàn.",run.Result);
        Assert.IsTrue(Final(run).Cells.All(c=>c.Label=="—"));
    }
    [TestMethod] public void HashShowsCollisionChainAndRejectsDuplicate()
    {
        var run=LearningLab.Run("hash","");
        Assert.IsTrue(run.Frames.Any(f=>f.Cells.Any(c=>c.Detail.Contains(" → "))));
        Assert.IsTrue(run.Frames.Any(f=>f.Explanation.Contains("Cùng bucket nhưng khác mã")));
        Assert.IsTrue(run.Result.Contains("trùng mã bị từ chối"));
    }
    [TestMethod] public void TrieFindsPrefixesAndMissingAccentedPrefix()
    {
        CollectionAssert.AreEquivalent(new[]{"AN","ANH","AN NA"},Keys(Final(LearningLab.Run("trie"," an "))));
        CollectionAssert.AreEqual(new[]{"BẢO"},Keys(Final(LearningLab.Run("trie","BẢ"))));
        Assert.AreEqual(0,Final(LearningLab.Run("trie","BA")).Cells.Length);
    }
    [TestMethod] public void MergeSortTraceShowsSplitAndMergeWithTieRule()
    {
        var run=LearningLab.Run("merge","21,14,28,21");
        CollectionAssert.AreEqual(new[]{"28","21","21","14"},Keys(Final(run)));
        Assert.AreEqual("HS03: 28 → HS01: 21 → HS04: 21 → HS02: 14",run.Result);
        CollectionAssert.AreEqual(new[]{"21","14","28","21"},Keys(run.Frames[0]));
        Assert.IsTrue(run.Frames.Any(f=>f.Title.StartsWith("Chia")));
        Assert.IsTrue(run.Frames.Any(f=>f.Title.StartsWith("Trộn")));
    }
    [TestMethod] public void BinarySearchFoundAndMissing()
    {
        Assert.AreEqual("Tìm thấy HS12.",LearningLab.Run("binary","19,3,12,8",12).Result);
        Assert.AreEqual("Không tìm thấy HS99.",LearningLab.Run("binary","19,3,12,8",99).Result);
    }
    [TestMethod] public void HeapShowsSwapsAndReturnsPriorityOrder()
    {
        var run=LearningLab.Run("heap","10,25,20,25");
        Assert.IsTrue(run.Frames.Any(f=>f.Title.Contains("vun lên")));
        Assert.AreEqual("HS02: 25 → HS04: 25 → HS03: 20 → HS01: 10",run.Result);
        CollectionAssert.AreEqual(new[]{"25","25","20","10"},Keys(Final(run)));
    }
    [TestMethod] public void TopKHandlesZeroTieAndTooLargeQuota()
    {
        Assert.AreEqual(0,Final(LearningLab.Run("topk","10,25,25",quota:0)).Cells.Length);
        Assert.AreEqual("HS02: 25 → HS03: 25",LearningLab.Run("topk","10,25,25",quota:2).Result);
        Assert.AreEqual(3,Final(LearningLab.Run("topk","10,25,25",quota:10000)).Cells.Length);
    }
    [TestMethod] public void AvlTraceIdentifiesFourRotations()
    {
        foreach(var (input,rotation) in new[]{("30,20,10","LL"),("10,20,30","RR"),("30,10,20","LR"),("10,30,20","RL")})
        {
            var run=LearningLab.Run("avl",input);
            Assert.IsTrue(run.Frames.Any(f=>f.Explanation.Contains(rotation+":")),rotation);
            Assert.AreEqual("20",Final(run).Tree!.Label);
            CollectionAssert.AreEqual(new[]{"10","20","30"},Keys(Final(run)));
            Assert.IsTrue(run.Result.Contains("AVL cân bằng: Có"));
        }
    }
    [TestMethod] public void BfsTracesReachableUnreachableAndSameVertex()
    {
        var run=LearningLab.Run("bfs","",from:FileStatus.NeedsCorrection,to:FileStatus.Verified);
        CollectionAssert.AreEqual(new[]{"Cần bổ sung","Chờ kiểm tra","Đã kiểm tra"},Keys(Final(run)));
        Assert.AreEqual(0,Final(LearningLab.Run("bfs","",from:FileStatus.Archived,to:FileStatus.Pending)).Cells.Length);
        Assert.AreEqual(1,Final(LearningLab.Run("bfs","",from:FileStatus.Archived,to:FileStatus.Archived)).Cells.Length);
    }
    [TestMethod] public void InvalidInputsAreRejected()
    {
        foreach(string value in new[]{"","31","-1","A","1,2,3,4,5,6,7,8,9,10,11"})Assert.ThrowsException<ArgumentException>(()=>LearningLab.Run("merge",value));
        Assert.ThrowsException<ArgumentException>(()=>LearningLab.Run("avl","1,1"));
        Assert.ThrowsException<ArgumentException>(()=>LearningLab.Run("binary","1",100));
        Assert.ThrowsException<ArgumentException>(()=>LearningLab.Run("topk","1",quota:-1));
        Assert.ThrowsException<ArgumentException>(()=>LearningLab.Run("trie",new string('A',21)));
        Assert.ThrowsException<ArgumentException>(()=>LearningLab.Run("bfs","",from:(FileStatus)99));
    }
    [TestMethod] public void LearningDoesNotMutateExistingWorkspace()
    {
        var workspace=new AdmissionWorkspace();workspace.Add(new Applicant("A","Mẫu","Nhóm A",8,8,8,true));
        var before=workspace.SnapshotJson();
        foreach(var topic in LearningLab.Topics)LearningLab.Run(topic.Id,topic.DefaultInput);
        Assert.AreEqual(before,workspace.SnapshotJson());Assert.IsTrue(workspace.CheckInvariant());
    }
}
