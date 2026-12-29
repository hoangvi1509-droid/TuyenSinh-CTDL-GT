using System.Security.Claims;
using TuyenSinh.Core;
namespace TuyenSinh.Web.Services;

public enum WorkPeriod { Hour,Today,SevenDays }
public sealed record OfficerLoad(string Code,int Completed,int Corrected,int Active)
{
    public int DistinctFiles {get;init;}
    public int RepeatResults=>Completed-DistinctFiles;
    public int Expiring {get;init;}
    public DateTimeOffset? Latest {get;init;}
}
public sealed record QueuePulse(DateTimeOffset At,int Pending,int InProgress,int Completed,OfficerLoad[] Officers)
{
    public int AwaitingLead {get;init;}
    public int Waiting=>Pending-InProgress-AwaitingLead;
    public long? MinutesLeft=>Pending==0?0:Completed==0?null:(long)Math.Ceiling(60d*Pending/Completed);
    public int? AfterThirty=>Pending==0?0:Completed==0?null:Math.Max(0,Pending-Completed/2);

    // Events have second precision. Calendar windows start at local midnight, inclusive.
    internal static DateTimeOffset LowerBound(DateTimeOffset now,WorkPeriod period)
    {
        var local=now.ToOffset(Intake.Vietnam);
        var midnight=new DateTimeOffset(local.Date,Intake.Vietnam);
        return period switch
        {
            WorkPeriod.Hour=>now.AddHours(-1),
            WorkPeriod.Today=>midnight.AddSeconds(-1),
            WorkPeriod.SevenDays=>midnight.AddDays(-6).AddSeconds(-1),
            _=>throw new ArgumentOutOfRangeException(nameof(period))
        };
    }
    public static QueuePulse Build(DateTimeOffset now,int pending,IEnumerable<ReviewActivity> log,
        IEnumerable<ReviewHold> holds,string? onlyOfficer=null,WorkPeriod period=WorkPeriod.Hour)
    {
        var since=LowerBound(now,period);
        var hour=now.AddHours(-1);
        var done=log.Where(x=>x.Time<=now &&
            x.Action.StartsWith("Ghi kết quả: ",StringComparison.Ordinal)).ToArray();
        var live=holds.Where(h=>h.Until>now).ToArray();
        var actions=done.Where(x=>x.Time>since).ToLookup(a=>a.Officer);
        var work=live.ToLookup(h=>h.Officer);
        var names=actions.Select(g=>g.Key).Union(work.Select(g=>g.Key)).OrderBy(x=>x,StringComparer.Ordinal);
        var rows=names.Where(n=>onlyOfficer is null || n==onlyOfficer)
            .Select(n=>new OfficerLoad(n,actions[n].Count(),actions[n].Count(x=>x.Action=="Ghi kết quả: "+Labels.Status(FileStatus.NeedsCorrection)),work[n].Count())
            {
                DistinctFiles=actions[n].Select(x=>x.ApplicantId).Distinct(StringComparer.Ordinal).Count(),
                Expiring=work[n].Count(x=>x.Until<=now.AddMinutes(1)),
                Latest=actions[n].Max(x=>(DateTimeOffset?)x.Time)
            }).ToArray();
        return new(now,pending,live.Length,done.Count(x=>x.Time>hour),rows);
    }
}

public sealed partial class SqliteWorkspaceStore
{
    public QueuePulse ReadPulse(ClaimsPrincipal actor,DemoAccounts accounts,WorkPeriod period=WorkPeriod.Hour)
    {
        accounts.RequireIntake(actor,IntakeId);
        accounts.RequireStaff(actor);
        string code=actor.FindFirstValue(ClaimTypes.NameIdentifier)!;
        bool admin=accounts.IsAdmin(actor);
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrantForOfficer(c,t,code);
        var now=reviewClock.GetUtcNow();
        var ws=ReadWorkspace(c,t).Workspace;
        var live=Leases(c,t).Where(l=>Pending(ws,l.Hold)).Select(l=>l.Hold).ToArray();
        var since=QueuePulse.LowerBound(now,period);
        if(since>now.AddHours(-1))since=now.AddHours(-1);
        var log=new List<ReviewActivity>();
        using(var cmd=Command(c,t,"SELECT officer,action,utc,applicant_id FROM review_activity WHERE utc>$a AND utc<=$b AND action LIKE $done",
            ("$a",since.ToUnixTimeSeconds()),("$b",now.ToUnixTimeSeconds()),("$done","Ghi kết quả: %")))
        using(var r=cmd.ExecuteReader())
            while(r.Read())log.Add(new(0,r.GetString(3),0,r.GetString(0),r.GetString(1),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2))));
        int second=Proposals(c,t).Count;
        t.Commit();
        accounts.RequireStaff(actor);
        accounts.RequireIntake(actor,IntakeId);
        return QueuePulse.Build(now,ws.Pending().Length,log,live,admin && accounts.IsAdmin(actor)?null:code,period) with {AwaitingLead=second};
    }
}
