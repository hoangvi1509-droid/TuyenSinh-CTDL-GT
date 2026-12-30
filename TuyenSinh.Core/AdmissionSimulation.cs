namespace TuyenSinh.Core;

public sealed record Placement(string Id,decimal? Points,int? Rank,string[] Choices,string? Track,
    int? Preference,string Explanation);
public sealed record TrackResult(StudyTrack Track,int Filled,decimal? LastScore);
public sealed record SimulationResult(Placement[] Rows,TrackResult[] Tracks,int Qualified,int Placed);

/// <summary>One shared score order. Pop each eligible applicant once and stop at their
/// first available choice. Neither the workspace nor its FIFO is mutated.</summary>
public static class AdmissionSimulation
{
    public static SimulationResult Run(AdmissionPlan plan,IEnumerable<Applicant> files,IEnumerable<StudyChoices> submissions)
    {
        plan.Validate();
        var heap=new ScoreHeap();
        var entries=new List<StudyChoices>(submissions);
        var applicants=new List<Applicant>(files);
        var index=new ChoiceIndex(entries.Count+applicants.Count);
        foreach(var list in entries)
        {
            var item=index.EntryFor(list.ApplicantId);
            if(item.Options is not null || list.Codes.Length>3)
                throw new ArgumentException("Danh sách nguyện vọng không hợp lệ.");
            item.Options=list;
        }
        var results=new TrackResult[plan.Tracks.Length];
        for(int i=0;i<results.Length;i++)
        {
            results[i]=new(plan.Tracks[i],0,null);
        }
        var rows=new List<Placement>();
        var skipped=new List<Placement>();
        foreach(var file in applicants)
        {
            var entry=index.EntryFor(file.Id);
            if(entry.Seen)throw new ArgumentException("Trùng mã hồ sơ "+file.Id+".");
            entry.Seen=true;
            var eligibility=plan.Criteria.Evaluate(file);
            if(eligibility.Passed)heap.Push(file);
            else
            {
                var requested=entry.Options is { } choices && choices.Revision==file.Revision
                    ? choices.Codes:Array.Empty<string>();
                skipped.Add(new(file.Id,file.RankingTotal,null,requested,null,null,eligibility.Explanation));
            }
        }
        int rank=0,placed=0;
        while(heap.Pop() is Applicant a)
        {
            rank++;
            var request=index.EntryFor(a.Id).Options;
            if(request is null || request.Revision!=a.Revision || request.Codes.Length==0)
            {
                string reason=request is not null && request.Revision!=a.Revision?
                    "Cần xác nhận lại sau khi sửa phiếu":"Chưa đăng ký nguyện vọng";
                rows.Add(new(a.Id,a.Total,rank,[],null,null,reason));
                continue;
            }
            var trace=new List<string>();
            int? preference=null;
            string? selected=null;
            for(int n=0;n<request.Codes.Length;n++)
            {
                var code=request.Codes[n];
                string prefix=$"NV{n+1} {code}";
                int slot=0;
                while(slot<results.Length && results[slot].Track.Code!=code)slot++;
                if(slot==results.Length){trace.Add(prefix+" không còn trong đợt");continue;}
                var state=results[slot];
                if(state.Track.Seats==0){trace.Add(prefix+" dừng nhận");continue;}
                if(a.Total<state.Track.Floor){trace.Add(prefix+$" dưới sàn {state.Track.Floor:0.##}");continue;}
                if(state.Filled>=state.Track.Seats){trace.Add(prefix+" đã đủ chỉ tiêu");continue;}
                results[slot]=state with { Filled=state.Filled+1,LastScore=a.Total };
                selected=code;preference=n+1;placed++;
                trace.Add(prefix+" còn chỗ");
                break;
            }
            rows.Add(new(a.Id,a.Total,rank,request.Codes,selected,preference,string.Join(" · ",trace)));
        }
        rows.AddRange(skipped);
        return new(rows.ToArray(),results,rank,placed);
    }

    // A chained hash table joins preferences to applications without a nested scan.
    private sealed class ChoiceIndex(int size)
    {
        internal sealed class Entry(string id,Entry? next)
        {
            public readonly string Id=id;
            public readonly Entry? Next=next;
            public StudyChoices? Options;
            public bool Seen;
        }
        private readonly Entry?[] buckets=new Entry?[Math.Max(17,size)];
        public Entry EntryFor(string id)
        {
            uint hash=2166136261;
            foreach(char ch in id)hash=unchecked((hash^ch)*16777619);
            int slot=(int)(hash%(uint)buckets.Length);
            for(var p=buckets[slot];p is not null;p=p.Next)if(p.Id==id)return p;
            return buckets[slot]=new Entry(id,buckets[slot]);
        }
    }
}
