namespace TuyenSinh.Core;

public enum SeatState { Unplaced, Waiting, Offered, Accepted, Declined }

/// <summary>The original placement stays intact when a seat is offered in a later round.</summary>
public sealed record SeatDecision(long RunId, Placement Original, string Name, int Revision, string? Track,
    string? Title, int? Preference, int Round, SeatState State, DateTimeOffset OfferedAt, DateTimeOffset? RepliedAt)
{
    public static string Label(SeatState state)=>state switch
    {
        SeatState.Waiting=>"Dự bị",SeatState.Offered=>"Chờ xác nhận",SeatState.Accepted=>"Đã xác nhận",
        SeatState.Declined=>"Đã từ chối",_=>"Chưa được xếp"
    };

    public SeatDecision Reply(bool accept,DateTimeOffset now)
    {
        if(State!=SeatState.Offered)throw new InvalidOperationException("Không còn lời mời cần trả lời. Hãy tải lại kết quả.");
        return this with { State=accept?SeatState.Accepted:SeatState.Declined,RepliedAt=now };
    }
}

public sealed record PlacementChange(string Id,Placement? Before,Placement? After);

public static class AdmissionRounds
{
    public static PlacementChange[] Compare(SimulationResult before,SimulationResult after)
    {
        var prior=before.Rows.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        var changes=new List<PlacementChange>();
        foreach(var row in after.Rows)
        {
            if(!prior.Remove(row.Id,out var old) || old.Track!=row.Track || old.Rank!=row.Rank ||
               old.Points!=row.Points || old.Preference!=row.Preference || old.Explanation!=row.Explanation ||
               !old.Choices.SequenceEqual(row.Choices))changes.Add(new(row.Id,old,row));
        }
        foreach(var row in prior.Values)changes.Add(new(row.Id,row,null));
        return changes.ToArray();
    }

    private static bool Eligible(Placement p,StudyTrack t)=>p.Rank.HasValue && t.Seats>0 &&
        p.Points>=t.Floor && Array.IndexOf(p.Choices,t.Code)>=0;

    public static SeatDecision Publish(long id,AdmissionPlan plan,Placement p,Applicant file,DateTimeOffset now)
    {
        if(file.Id!=p.Id)throw new InvalidOperationException("Sai mã hồ sơ.");
        var track=plan.Tracks.SingleOrDefault(t=>t.Code==p.Track);
        var state=track!=null?SeatState.Offered:plan.Tracks.Any(t=>Eligible(p,t))?SeatState.Waiting:SeatState.Unplaced;
        return new(id,p,file.Name,file.Revision,p.Track,track?.Title,p.Preference,track==null?0:1,state,now,null);
    }

    /// <summary>Only vacancies are filled. Keep all outstanding and accepted seats.
    /// Reuse the original Max-Heap rank and preference order, independently of database read order.</summary>
    public static SeatDecision[] Supplement(AdmissionPlan plan,SeatDecision[] all,DateTimeOffset now)
    {
        var seats=plan.Tracks.ToDictionary(t=>t.Code,t=>t.Seats,StringComparer.Ordinal);
        int round=1;
        foreach(var d in all)
        {
            round=Math.Max(round,d.Round);
            if(d.State is SeatState.Accepted or SeatState.Offered)
                if(d.Track is null || !seats.ContainsKey(d.Track) || --seats[d.Track]<0)
                    throw new InvalidOperationException("Số chỗ đã giữ vượt cấu hình.");
        }
        var queue=new ReviewQueue();
        var waiting=all.Where(d=>d.State==SeatState.Waiting).OrderBy(d=>d.Original.Rank).ToArray();
        var byId=waiting.ToDictionary(d=>d.Original.Id,StringComparer.Ordinal);
        foreach(var d in waiting)queue.Enqueue(d.Original.Id);
        var added=new List<SeatDecision>();
        while(queue.Dequeue() is string id)
        {
            var d=byId[id];
            for(int i=0;i<d.Original.Choices.Length;i++)
            {
                string code=d.Original.Choices[i];
                if(!seats.TryGetValue(code,out int left) || left==0)continue;
                var track=plan.Tracks.Single(t=>t.Code==code);
                if(!Eligible(d.Original,track))continue;
                seats[code]--;
                added.Add(d with {Track=code,Title=track.Title,Round=round+1,Preference=i+1,
                    State=SeatState.Offered,OfferedAt=now});
                break;
            }
        }
        return added.ToArray();
    }
}
