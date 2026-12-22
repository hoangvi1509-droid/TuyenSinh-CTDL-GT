using System.Security.Claims;

namespace TuyenSinh.Web.Services;

public sealed record TrafficInterval(DateTimeOffset End,int Received,int Completed)
{
    public string Range=>End.AddMinutes(-5).ToOffset(Intake.Vietnam).ToString("HH:mm:ss")+" – "+
        End.ToOffset(Intake.Vietnam).ToString("HH:mm:ss");
}

/// <summary>Events, not unique people. Buckets are open on the left and closed on the right.</summary>
public sealed record IntakeTraffic(DateTimeOffset At,long Version,int Held,int Lead,int Appeals,TrafficInterval[] Series)
{
    public int Received=>Series.Sum(x=>x.Received);
    public int Completed=>Series.Sum(x=>x.Completed);
    public int Peak=>Math.Max(1,Series.Max(x=>Math.Max(x.Received,x.Completed)));
}

public sealed partial class SqliteWorkspaceStore
{
    public IntakeTraffic Traffic(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        accounts.RequireAdmin(actor);
        accounts.RequireIntake(actor,IntakeId);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var until=reviewClock.GetUtcNow().ToUnixTimeSeconds();
        var at=DateTimeOffset.FromUnixTimeSeconds(until);
        var series=Enumerable.Range(0,12).Select(i=>new TrafficInterval(at.AddMinutes((i-11)*5),0,0)).ToArray();
        // Aggregate in the database. Never load a registration, an attachment or a workspace snapshot here.
        using(var cmd=Command(c,t,"""
            SELECT (utc-$starttime-1)/300 AS slot,COUNT(*) AS total,0 AS kind
            FROM submission_receipts WHERE utc>$starttime AND utc<=$endtime GROUP BY (utc-$starttime-1)/300
            UNION ALL
            SELECT (utc-$starttime-1)/300 AS slot,COUNT(*) AS total,1 AS kind
            FROM review_activity WHERE utc>$starttime AND utc<=$endtime AND action LIKE $done
            GROUP BY (utc-$starttime-1)/300
            """,("$starttime",until-3600),("$endtime",until),("$done","Ghi kết quả: %")))
        using(var r=cmd.ExecuteReader())
        {
            while(r.Read())
            {
                int index=Convert.ToInt32(r[0]),total=Convert.ToInt32(r[1]);
                series[index]=Convert.ToInt32(r[2])==0
                    ? series[index] with {Received=total} : series[index] with {Completed=total};
            }
        }
        using var counts=Command(c,t,"""
            SELECT version,
                (SELECT COUNT(*) FROM review_assignments WHERE until_utc>$now),
                (SELECT COUNT(*) FROM review_opinions WHERE phase=0),
                (SELECT COUNT(*) FROM appeal_cases WHERE phase IN (0,1))
            FROM workspace WHERE id=1
            """,("$now",until));
        using var reader=counts.ExecuteReader();
        if(!reader.Read())throw new InvalidOperationException("Đợt chưa sẵn sàng.");
        var result=new IntakeTraffic(at,reader.GetInt64(0),Convert.ToInt32(reader[1]),
            Convert.ToInt32(reader[2]),Convert.ToInt32(reader[3]),series);
        reader.Close();t.Commit();
        accounts.RequireAdmin(actor);
        return result;
    }
}
