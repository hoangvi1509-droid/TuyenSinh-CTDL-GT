using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;
[TestClass]
public class ScaleTrialTests
{
    [TestMethod] public void EverySizeIsChecked()
    {
        foreach(int n in new[]{10000,50000,100000})
        {
            var r=ScaleTrial.Run(n);
            Assert.AreEqual(n-40,r.Pending);Assert.AreEqual(10000,r.Matched);
            Console.WriteLine($"V7.9 core n={n} build={r.SeedMs} check={r.CheckMs} lookup={r.LookupsMs} sort={r.SortMs} ms");
        }
    }
    [TestMethod] public void InvalidScaleAndCancellation()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(()=>ScaleTrial.Create(100001));
        Assert.ThrowsException<OperationCanceledException>(()=>ScaleTrial.Run(10000,new CancellationToken(true)));
    }
    [TestMethod] public void DuplicateAndMissingQueueIdsStillRejected()
    {
        var workspace=AdmissionWorkspace.Sample();
        var json=JsonNode.Parse(workspace.SnapshotJson())!;
        var waiting=json["Pending"]!.AsArray();
        waiting[1]=waiting[0]!.GetValue<string>();
        Assert.ThrowsException<InvalidDataException>(()=>AdmissionWorkspace.Restore(json.ToJsonString()));
        waiting.RemoveAt(1);
        Assert.ThrowsException<InvalidDataException>(()=>AdmissionWorkspace.Restore(json.ToJsonString()));
    }
    [TestMethod] public void CheckpointRetainsOrderAndHistory()
    {
        var ws=ScaleTrial.Create(10000);
        var reopened=AdmissionWorkspace.Restore(ws.SnapshotJson());
        CollectionAssert.AreEqual(ws.Pending(),reopened.Pending());
        Assert.AreEqual(40,reopened.ReviewHistory().Count);
        Assert.AreEqual("LOAD-010000",reopened.Find("load-010000")!.Id);
    }
}
