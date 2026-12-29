using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
[TestClass]
public class RoundTests
{
    private static AdmissionPlan Plan()=>new(1,new(15,4),true,[new("A","An toàn",1,25),new("B","Kỹ thuật",1,18)]);
    private static Applicant File(string id,decimal mark)=>new(id,"=HYPERLINK(1)","Nhóm A",mark,mark,mark,true,FileStatus.Verified);
    private static SeatDecision[] Results()
    {
        var people=new[]{File("A",10),File("B",9),File("C",8),File("D",8),File("E",5)};
        var run=AdmissionSimulation.Run(Plan(),people,people.Select(p=>new StudyChoices(p.Id,1,1,["A","B"])));
        return run.Rows.Select(p=>AdmissionRounds.Publish(1,Plan(),p,people.Single(f=>f.Id==p.Id),DateTimeOffset.UnixEpoch)).ToArray();
    }
    [TestMethod] public void SupplementUsesOriginalOrderAndSkipsHighFloor()
    {
        var rows=Results();var now=DateTimeOffset.UtcNow;
        Assert.AreEqual(SeatState.Unplaced,rows[4].State);
        rows[0]=rows[0].Reply(false,now);rows[1]=rows[1].Reply(false,now);
        Array.Reverse(rows);
        var next=AdmissionRounds.Supplement(Plan(),rows,now).Single();
        Assert.AreEqual("C",next.Original.Id);
        Assert.AreEqual("B",next.Track);
        Assert.AreEqual(2,next.Preference!.Value);
        Assert.AreEqual(2,next.Round);
    }
    [TestMethod] public void ComparisonTracksMovesAdditionsAndRemovals()
    {
        var rows=Results().Select(d=>d.Original).ToArray();
        var before=new SimulationResult(rows,[],5,2);
        var change=before with {Rows=[rows[1],rows[0] with {Track="B"},rows[2],rows[3],rows[4] with {Id="Z"}]};
        Assert.AreEqual(0,AdmissionRounds.Compare(before,before).Length);
        var diff=AdmissionRounds.Compare(before,change);
        Assert.AreEqual(3,diff.Length);
        Assert.IsTrue(diff.Any(x=>x.Before==null && x.Id=="Z"));
        Assert.IsTrue(diff.Any(x=>x.After==null && x.Id=="E"));
    }
    [TestMethod] public void LessonUsesRealHeapOrderAndFifo()
    {
        var frames=AllocationLesson.Build();
        Assert.IsTrue(frames.Any(x=>x.Heap.Length==5 && x.Heap[0].Id=="A"));
        CollectionAssert.AreEqual(new[]{"D","E"},frames[^2].Queue);
        CollectionAssert.AreEqual(new[]{"E"},frames[^1].Queue);
        CollectionAssert.AreEqual(new[]{"B → KT","C → KT","D → AT"},frames[^1].Assigned);
    }
    [TestMethod] public void WorkbookUsesLiteralCellsAndSeparatesReserve()
    {
        var board=new RoundBoard([new(1,1,1,2,5,"admin",DateTimeOffset.UtcNow,2)],Results());
        using var zip=new ZipArchive(new MemoryStream(SelectionDocuments.Workbook(board,"Mô phỏng")));
        XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var sheet=zip.GetEntry("xl/worksheets/sheet2.xml")!.Open();
        var doc=XDocument.Load(sheet);
        Assert.AreEqual(3,doc.Descendants(ns+"row").Count());
        Assert.IsFalse(doc.Descendants(ns+"f").Any());
        Assert.IsTrue(doc.Descendants(ns+"t").Any(x=>x.Value=="=HYPERLINK(1)"));
        Assert.ThrowsException<InvalidOperationException>(()=>SelectionDocuments.Letter(board.Decisions[2],"Đợt"));
    }
}
