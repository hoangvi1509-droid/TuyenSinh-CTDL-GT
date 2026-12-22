using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record RoutingResult(ReviewTicket? Ticket,string Message);
public sealed record ReadyOfficer(string Code,long Since,int Completed);

/// <summary>One pass over ready officers. Equal hourly workloads prefer the earliest request.</summary>
public static class BalancedRouting
{
    public static ReadyOfficer? Choose(IEnumerable<ReadyOfficer> officers)
    {
        ReadyOfficer? best=null;
        foreach(var o in officers)
            if(best is null || o.Completed<best.Completed || (o.Completed==best.Completed &&
               (o.Since<best.Since || (o.Since==best.Since && string.CompareOrdinal(o.Code,best.Code)<0))))
                best=o;
        return best;
    }
}

public sealed partial class SqliteWorkspaceStore
{
    private void EnsureWaiters(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.review_waiters',N'U') IS NULL
                CREATE TABLE dbo.review_waiters(officer nvarchar(64) NOT NULL PRIMARY KEY,
                    handle nvarchar(64) NOT NULL,joined_ms bigint NOT NULL,expires_ms bigint NOT NULL);
            """:"""
            CREATE TABLE IF NOT EXISTS review_waiters(officer TEXT PRIMARY KEY,
                handle TEXT NOT NULL,joined_ms INTEGER NOT NULL,expires_ms INTEGER NOT NULL);
            """);
    }

    public RoutingResult Route(ClaimsPrincipal actor,DemoAccounts accounts,Guid tab,bool leave=false)
    {
        if(tab==Guid.Empty)throw new ArgumentException("Thiếu phiên nhận tự động.");
        var officer=StaffCode(actor,accounts);
        var session=actor.FindFirstValue(AdmissionRoles.SessionClaim)!;
        string handle=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(session+"|"+tab.ToString("N"))));
        using var c=Open();using var t=BeginStore(c);
        RequireGrantForOfficer(c,t,officer);
        var instant=reviewClock.GetUtcNow();
        long now=instant.ToUnixTimeMilliseconds();
        Execute(c,t,"DELETE FROM review_waiters WHERE expires_ms<=$n",("$n",now));
        RoutingResult Done(string message,ReviewTicket? ticket=null){t.Commit();return new(ticket,message);}
        if(leave)
        {
            Execute(c,t,"DELETE FROM review_waiters WHERE handle=$h AND officer=$o",("$h",handle),("$o",officer));
            return Done("Đã dừng nhận tự động.");
        }
        if(Policy(c,t).Lead==officer)throw new InvalidOperationException("Trưởng ban chỉ duyệt cấp hai trong đợt này.");
        var saved=ReadWorkspace(c,t);
        var active=ActiveAssignments(c,t,saved.Workspace,instant);
        if(active.Any(a=>a.Hold.Officer==officer))throw new InvalidOperationException("Bạn đang giữ một hồ sơ ở tab khác.");
        var pool=new List<ReadyOfficer>();
        bool joined=false;
        using(var cmd=Command(c,t,"""
            SELECT w.officer,w.handle,w.joined_ms,COUNT(a.officer) FROM review_waiters w
            LEFT JOIN review_activity a ON a.officer=w.officer AND a.utc>$fromtime AND a.utc<=$totime
                AND a.action LIKE $done
            GROUP BY w.officer,w.handle,w.joined_ms
            """,("$fromtime",instant.AddHours(-1).ToUnixTimeSeconds()),("$totime",instant.ToUnixTimeSeconds()),("$done","Ghi kết quả: %")))
        using(var r=cmd.ExecuteReader())
            while(r.Read())
            {
                string code=r.GetString(0);
                if(code==officer)
                {
                    if(r.GetString(1)!=handle)throw new InvalidOperationException("Đang đợi ở tab khác. Dừng tab đó hoặc chờ 12 giây sau khi đóng.");
                    joined=true;
                }
                if(!active.Any(a=>a.Hold.Officer==code))pool.Add(new(code,r.GetInt64(2),r.GetInt32(3)));
            }
        if(!joined)
        {
            Execute(c,t,"INSERT INTO review_waiters(officer,handle,joined_ms,expires_ms) VALUES($o,$h,$n,$e)",
                ("$o",officer),("$h",handle),("$n",now),("$e",now+12000));
            return Done("Đã đăng ký. Đang so số lượt hoàn tất trong 60 phút qua…");
        }
        Execute(c,t,"UPDATE review_waiters SET expires_ms=$e WHERE officer=$o",("$o",officer),("$e",now+12000));
        var winner=BalancedRouting.Choose(pool)!;
        if(winner.Code!=officer)return Done("Đang chờ đến lượt theo tải công việc.");
        if(now-winner.Since<2000)return Done("Đang tập hợp cán bộ sẵn sàng…");
        var id=NextFree(c,t,saved.Workspace,active);
        if(id is null)return Done("Chưa có hồ sơ trống. Hệ thống sẽ tự kiểm tra lại.");
        var ticket=Assign(c,t,saved,officer,session,saved.Workspace.Find(id)!,instant);
        return Done($"Đã nhận theo tải · {winner.Completed} lượt hoàn tất trong 60 phút vừa qua.",ticket);
    }
}
