namespace TuyenSinh.Core;

public sealed record AllocationFrame(string Step,Applicant[] Heap,string[] Queue,string[] Assigned,int FreeA,int FreeB);

/// <summary>Small deterministic trace with a tie and a vacancy. Uses production heap operations
/// and the production simulation for the actual choice decisions.</summary>
public static class AllocationLesson
{
    public static AllocationFrame[] Build()
    {
        Applicant File(string id,decimal mark)=>new(id,id,"Nhóm A",mark,mark,mark,true,FileStatus.Verified);
        Applicant[] files=[File("D",7),File("C",8),File("A",9),File("B",8),File("E",6)];
        var plan=new AdmissionPlan(1,new(18,5),true,[new("AT","An toàn",1,18),new("KT","Kỹ thuật",2,18)]);
        var picks=files.Select(x=>new StudyChoices(x.Id,1,1,["AT","KT"])).ToArray();
        var result=AdmissionSimulation.Run(plan,files,picks);
        var lookup=new IdIndex();var list=new ApplicantList();
        var heap=new ScoreHeap();var queue=new ReviewQueue();
        var frames=new List<AllocationFrame>();var assigned=new List<string>();
        int a=1,b=2;
        Applicant[] current=[];
        void Note(string text)=>frames.Add(new(text,current,queue.Snapshot(),assigned.ToArray(),a,b));
        void Trace(string step,Applicant[] array){current=array;Note(step.Replace("; ",", "));}
        foreach(var f in files)
        {
            lookup.Add(f.Id,list.Add(f));
            heap.PushTraced(f,Trace);
        }
        int rank=0;
        while(heap.PopTraced(Trace) is Applicant top)
        {
            var row=result.Rows[rank++];
            if(top.Id!=row.Id)throw new InvalidOperationException("Sai thứ tự heap.");
            if(row.Track=="AT")a--;
            if(row.Track=="KT")b--;
            if(row.Track==null)queue.Enqueue(top.Id);
            else assigned.Add($"{top.Id} → {row.Track}");
            Note($"{top.Id} · {row.Explanation}");
        }
        a++;assigned.Remove("A → AT");
        Note("A từ chối. AT có một chỗ trống.");
        if(queue.Dequeue() is string next && lookup.Find(next) is { } node)
        {
            a--;assigned.Add(next+" → AT");
            Note($"FIFO lấy {next}. Tra bảng băm được {node.Value.Total:0.##} điểm, đủ sàn AT. E tiếp tục chờ.");
        }
        return frames.ToArray();
    }
}
