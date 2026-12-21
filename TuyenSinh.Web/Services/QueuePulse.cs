using System.Security.Claims;
using TuyenSinh.Core;
namespace TuyenSinh.Web.Services;

public sealed record OfficerLoad(string Code,int Completed,int Corrected,int Active);
public sealed record QueuePulse(DateTimeOffset At,int Pending,int InProgress,int Completed,OfficerLoad[] Officers)
{
    public int AwaitingLead {get;init;}
    public int Waiting=>Pending-InProgress-AwaitingLead;
    public long? MinutesLeft=>Pending==0?0:Completed==0?null:(long)Math.Ceiling(60d*Pending/Completed);
    public int? AfterThirty=>Pending==0?0:Completed==0?null:Math.Max(0,Pending-Completed/2);

    public static QueuePulse Build(DateTimeOffset now,int pending,IEnumerable<ReviewActivity> log,
        IEnumerable<ReviewHold> holds,string? onlyOfficer=null)
    {
        var done=log.Where(x=>x.Time>now.AddHours(-1) && x.Time<=now &&
            x.Action.StartsWith("Ghi kết quả: ",StringComparison.Ordinal)).ToArray();
        var live=holds.Where(h=>h.Until>now).ToArray();
        var actions=done.ToLookup(a=>a.Officer);
        var work=live.ToLookup(h=>h.Officer);
        var names=actions.Select(g=>g.Key).Union(work.Select(g=>g.Key)).OrderBy(x=>x,StringComparer.Ordinal);
        var rows=names.Where(n=>onlyOfficer is null || n==onlyOfficer)
            .Select(n=>new OfficerLoad(n,actions[n].Count(),actions[n].Count(x=>x.Action=="Ghi kết quả: "+Labels.Status(FileStatus.NeedsCorrection)),work[n].Count())).ToArray();
        return new(now,pending,live.Length,done.Length,rows);
    }
}

public sealed partial class SqliteWorkspaceStore
{
    public QueuePulse ReadPulse(ClaimsPrincipal actor,DemoAccounts accounts)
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
        var log=new List<ReviewActivity>();
        using(var cmd=Command(c,t,"SELECT officer,action,utc FROM review_activity WHERE utc>$a AND utc<=$b",
            ("$a",now.AddHours(-1).ToUnixTimeSeconds()),("$b",now.ToUnixTimeSeconds())))
        using(var r=cmd.ExecuteReader())
            while(r.Read())log.Add(new(0,"",0,r.GetString(0),r.GetString(1),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2))));
        int second=Proposals(c,t).Count;
        t.Commit();
        return QueuePulse.Build(now,ws.Pending().Length,log,live,admin?null:code) with {AwaitingLead=second};
    }
}
