using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;
[TestClass] public class WorkspaceTests
{
    private static Applicant A(string id,decimal score=8,bool docs=true,string name="Thí sinh mẫu")=>new(id,name,"Nhóm A",score,score,score,docs);
    [TestMethod] public void DuplicateNormalizedId(){var w=new AdmissionWorkspace();w.Add(A("hs01"));Assert.ThrowsException<InvalidOperationException>(()=>w.Add(A(" HS01 ")));Assert.AreEqual(1,w.All().Count);}
    [TestMethod] public void FifoAndCorrection(){var w=new AdmissionWorkspace();w.Add(A("A",docs:false));w.Add(A("B"));Assert.AreEqual(FileStatus.NeedsCorrection,w.ReviewNext().Status);w.Edit(A("A"));Assert.AreEqual("B",w.ReviewNext().Id);Assert.AreEqual("A",w.ReviewNext().Id);Assert.IsTrue(w.CheckInvariant());}
    [TestMethod] public void ArchiveRemovesQueue(){var w=new AdmissionWorkspace();w.Add(A("A"));w.Archive("A");Assert.AreEqual(0,w.Pending().Length);Assert.ThrowsException<InvalidOperationException>(()=>w.Edit(A("A")));Assert.IsTrue(w.CheckInvariant());}
    [TestMethod] public void InvalidScore(){var w=new AdmissionWorkspace();Assert.ThrowsException<ArgumentException>(()=>w.Add(A("A",11)));Assert.AreEqual(0,w.All().Count);}
    [TestMethod] public void RankingOnlyVerifiedAndTie(){var w=new AdmissionWorkspace();w.Add(A("B"));w.Add(A("A"));w.Add(A("C",10));w.ReviewNext();w.ReviewNext();var ranked=w.Rank("Nhóm A",1);Assert.AreEqual(2,ranked.Count);Assert.AreEqual("A",ranked[0].Applicant.Id);Assert.IsTrue(ranked[0].InSampleQuota);Assert.IsFalse(ranked[1].InSampleQuota);}
    [TestMethod] public void PrefixAndBinary(){var w=new AdmissionWorkspace();w.Add(A("A",name:"Nguyễn mẫu"));w.Add(A("B",name:"Trần mẫu"));Assert.AreEqual("A",w.SearchPrefix("NGUYỄN")[0].Id);Assert.AreEqual("B",w.FindBinary("b")!.Id);Assert.IsNull(w.FindBinary("C"));}
    [TestMethod] public void RangeInclusive(){var w=new AdmissionWorkspace();w.Add(A("A",5));w.Add(A("B",8));w.Add(A("C",8));w.ReviewNext();w.ReviewNext();w.ReviewNext();Assert.AreEqual(2,w.CountRange(24,24));Assert.AreEqual(3,w.CountRange(15,24));}
    [TestMethod] public void AvlBalanceAndUniqueSequence(){var tree=new AuditAvl();for(int i=1;i<=100;i++)tree.Add(new(i,DateTimeOffset.Now,"A","Test"));Assert.IsTrue(tree.IsBalanced());Assert.AreEqual(11,tree.Range(10,20).Count);Assert.AreEqual(50L,tree.Find(50)!.Sequence);}
    [TestMethod] public void QueueWrapResize(){var q=new ReviewQueue();for(int i=0;i<40;i++)q.Enqueue(i.ToString());for(int i=0;i<20;i++)Assert.AreEqual(i.ToString(),q.Dequeue());for(int i=40;i<90;i++)q.Enqueue(i.ToString());for(int i=20;i<90;i++)Assert.AreEqual(i.ToString(),q.Dequeue());Assert.IsNull(q.Dequeue());}
    [TestMethod] public void WorkflowBfs(){var p=Workflow.Path(FileStatus.NeedsCorrection,FileStatus.Verified);Assert.AreEqual(3,p.Count);Assert.AreEqual(FileStatus.Pending,p[1]);Assert.AreEqual(0,Workflow.Path(FileStatus.Archived,FileStatus.Pending).Count);}
    [TestMethod] public void SampleConservation(){var w=AdmissionWorkspace.Sample();Assert.AreEqual(36,w.All().Count);Assert.AreEqual(18,w.Pending().Length);Assert.IsTrue(w.CheckInvariant());}
    [TestMethod] public void HashResizes(){var w=new AdmissionWorkspace();for(int i=0;i<300;i++)w.Add(A($"H{i}"));for(int i=0;i<300;i++)Assert.IsNotNull(w.Find($"h{i}"));Assert.IsTrue(w.CheckInvariant());}
}
