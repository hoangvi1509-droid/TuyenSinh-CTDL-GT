using System.Data.Common;
using System.Security.Claims;

namespace TuyenSinh.Web.Services;

public sealed record OfficerGrant(int IntakeId,string Officer,bool Enabled,long Revision);
public sealed record IntakeAudit(long Sequence,int IntakeId,string Name,string Actor,string Action,string Detail,DateTimeOffset Time);

/// <summary>Administrative directory is global. A staff session retains its original grant revision.</summary>
public sealed class IntakeAccess(SqliteWorkspaceStore root,DemoAccounts accounts)
{
    public List<OfficerGrant> List(ClaimsPrincipal actor,int intake)
    {
        accounts.RequireAdmin(actor);
        return root.ListGrants(intake).Where(row=>!accounts.PersonalOnly || DemoAccounts.OfficerName(row.Officer)).ToList();
    }
    public void Set(ClaimsPrincipal actor,OfficerGrant previous,bool enabled)
    {
        accounts.RequireAdmin(actor);
        if((previous.Officer is not ("canbo" or "canbo2") && !DemoAccounts.OfficerName(previous.Officer)) || previous.Enabled==enabled)
            throw new ArgumentException("Chọn đúng tài khoản cán bộ và thao tác.");
        var target=root.ForIntake(previous.IntakeId);
        _=target.LoadOrCreate();
        target.SetGrant(actor.Identity!.Name!,previous,enabled);
        if(!enabled)accounts.ForgetStaffSessions(previous.Officer,previous.IntakeId);
    }
    public List<IntakeAudit> Recent(ClaimsPrincipal actor,int? intake=null)
    {
        accounts.RequireAdmin(actor);return root.RecentEvents(intake);
    }
}

public sealed partial class SqliteWorkspaceStore
{
    private static void EnsureGovernance(DbConnection c,DbTransaction t,bool server)
    {
        Execute(c,t,server?"""
            IF OBJECT_ID(N'dbo.intake_permissions',N'U') IS NULL
                CREATE TABLE dbo.intake_permissions(
                    intake_id int NOT NULL REFERENCES dbo.admission_intakes(id),officer nvarchar(64) NOT NULL,
                    enabled int NOT NULL CHECK(enabled IN (0,1)),revision bigint NOT NULL,PRIMARY KEY(intake_id,officer));
            IF OBJECT_ID(N'dbo.intake_events',N'U') IS NULL
                CREATE TABLE dbo.intake_events(
                    event_id bigint IDENTITY(1,1) PRIMARY KEY,intake_id int NOT NULL REFERENCES dbo.admission_intakes(id),
                    actor nvarchar(64) NOT NULL,action nvarchar(80) NOT NULL,detail nvarchar(500) NOT NULL,utc bigint NOT NULL);
            """:"""
            CREATE TABLE IF NOT EXISTS intake_permissions(
                intake_id INTEGER NOT NULL REFERENCES admission_intakes(id),officer TEXT NOT NULL,
                enabled INTEGER NOT NULL CHECK(enabled IN (0,1)),revision INTEGER NOT NULL,PRIMARY KEY(intake_id,officer));
            CREATE TABLE IF NOT EXISTS intake_events(
                event_id INTEGER PRIMARY KEY AUTOINCREMENT,intake_id INTEGER NOT NULL REFERENCES admission_intakes(id),
                actor TEXT NOT NULL,action TEXT NOT NULL,detail TEXT NOT NULL,utc INTEGER NOT NULL);
            """);
        EnsureOfficers(c,t,server);
        SeedGrants(c,t);
    }
    private static void SeedGrants(DbConnection c,DbTransaction t)
    {
        SeedPersonalGrants(c,t);
        foreach(string officer in new[]{"canbo","canbo2"})
            Execute(c,t,"""
                INSERT INTO intake_permissions(intake_id,officer,enabled,revision)
                SELECT d.id,$o,CASE WHEN d.id=0 THEN 1 ELSE 0 END,1 FROM admission_intakes d
                WHERE NOT EXISTS (SELECT 1 FROM intake_permissions p WHERE p.intake_id=d.id AND p.officer=$o)
                """,("$o",officer));
    }
    private static long? PermissionVersion(DbConnection c,DbTransaction t,int intake,string officer)
    {
        using var cmd=Command(c,t,"SELECT revision FROM intake_permissions WHERE intake_id=$i AND officer=$o AND enabled=1",
            ("$i",intake),("$o",officer));
        var value=cmd.ExecuteScalar();
        return value is null || value==DBNull.Value?null:Convert.ToInt64(value);
    }
    internal long? PermissionVersion(int intake,string officer)
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var revision=PermissionVersion(c,t,intake,officer);
        t.Commit();return revision;
    }
    private void RequireGrantForOfficer(DbConnection c,DbTransaction t,string officer)
    {
        if(officer!="admin" && PermissionVersion(c,t,IntakeId,officer) is null)
            throw new UnauthorizedAccessException("Phiên không có quyền xử lý đợt này.");
    }
    internal List<OfficerGrant> ListGrants(int id)
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var rows=new List<OfficerGrant>();
        using(var cmd=Command(c,t,"SELECT officer,enabled,revision FROM intake_permissions WHERE intake_id=$id ORDER BY officer",("$id",id)))
        using(var r=cmd.ExecuteReader())
            while(r.Read())rows.Add(new(id,r.GetString(0),r.GetInt32(1)==1,r.GetInt64(2)));
        t.Commit();return rows;
    }
    internal void SetGrant(string actor,OfficerGrant previous,bool enabled)
    {
        using var c=Open();using var t=BeginStore(c);
        using(var cmd=Command(c,t,"UPDATE intake_permissions SET enabled=$e,revision=revision+1 WHERE intake_id=$i AND officer=$o AND revision=$r AND enabled=$old",
            ("$e",enabled?1:0),("$i",IntakeId),("$o",previous.Officer),("$r",previous.Revision),("$old",previous.Enabled?1:0)))
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Quyền vừa thay đổi. Cập nhật danh sách trước khi tiếp tục.");
        if(!enabled)
        {
            foreach(var lease in Leases(c,t))
                if(lease.Hold.Officer==previous.Officer)
                {
                    Activity(c,t,lease.Hold,"Nhả do thu hồi quyền",reviewClock.GetUtcNow());
                    RemoveLease(c,t,lease);
                }
        }
        AuditIntake(c,t,IntakeId,actor,enabled?"Cấp quyền":"Thu hồi quyền",previous.Officer);
        t.Commit();
    }
    private void AuditIntake(DbConnection c,DbTransaction t,int id,string actor,string action,string detail)
        =>Execute(c,t,"INSERT INTO intake_events(intake_id,actor,action,detail,utc) VALUES($i,$a,$k,$d,$u)",
            ("$i",id),("$a",actor),("$k",action),("$d",detail),("$u",reviewClock.GetUtcNow().ToUnixTimeSeconds()));

    internal List<IntakeAudit> RecentEvents(int? id)
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        string sql=(sqlServer?"SELECT TOP (50) ":"SELECT ")+
            "e.event_id,e.intake_id,d.title,e.actor,e.action,e.detail,e.utc FROM intake_events e JOIN admission_intakes d ON d.id=e.intake_id "+
            "WHERE $i=-1 OR e.intake_id=$i ORDER BY e.event_id DESC"+(sqlServer?"":" LIMIT 50");
        var results=new List<IntakeAudit>();
        using(var cmd=Command(c,t,sql,("$i",id??-1)))
        using(var r=cmd.ExecuteReader())while(r.Read())
            results.Add(new(r.GetInt64(0),r.GetInt32(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(6))));
        t.Commit();return results;
    }
    internal void RecordExport(string actor,string action,long version,long? schedule=null)
    {
        using var c=Open();using var t=BeginStore(c);
        if(schedule.HasValue)
        {
            using var cmd=Command(c,t,"SELECT COUNT(*) FROM admission_intakes WHERE id=$i AND revision=$s AND EXISTS (SELECT 1 FROM workspace WHERE id=1 AND version=$v)",
                ("$i",IntakeId),("$s",schedule.Value),("$v",version));
            if(Convert.ToInt32(cmd.ExecuteScalar())!=1)throw new InvalidOperationException("Dữ liệu thay đổi. Cập nhật thống kê trước khi xuất lại.");
        }
        AuditIntake(c,t,IntakeId,actor,action,"Bản lưu "+version);
        t.Commit();
    }
}
