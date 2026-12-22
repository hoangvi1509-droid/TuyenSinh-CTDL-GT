using System.Data.Common;

namespace TuyenSinh.Web.Services;

public sealed partial class SqliteWorkspaceStore
{
    private static void EnsureOfficers(DbConnection c,DbTransaction t,bool server)
    {
        Execute(c,t,server?"""
            IF OBJECT_ID(N'dbo.officer_logins',N'U') IS NULL
              CREATE TABLE dbo.officer_logins(
                username nvarchar(64) PRIMARY KEY,first_intake int NOT NULL REFERENCES dbo.admission_intakes(id),
                invite_digest nvarchar(64) NOT NULL,expires bigint NOT NULL,
                password_hash nvarchar(500) NOT NULL,protected_seed nvarchar(1000) NOT NULL,last_step bigint NOT NULL);
            """:"""
            CREATE TABLE IF NOT EXISTS officer_logins(
                username TEXT PRIMARY KEY,first_intake INTEGER NOT NULL REFERENCES admission_intakes(id),
                invite_digest TEXT NOT NULL,expires INTEGER NOT NULL,
                password_hash TEXT NOT NULL,protected_seed TEXT NOT NULL,last_step INTEGER NOT NULL);
            """);
    }

    internal bool HasPersonalAdmin()
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        using var cmd=Command(c,t,"SELECT 1 FROM officer_logins WHERE username='admin'");
        bool result=cmd.ExecuteScalar() is not null;t.Commit();return result;
    }

    internal void Invite(string name,string digest,int intake,DateTimeOffset expires,string actor,bool bootstrap=false)
    {
        using var c=Open();using var t=BeginStore(c);
        using var existing=Command(c,t,"SELECT password_hash FROM officer_logins WHERE username=$u",("$u",name));
        var previous=existing.ExecuteScalar();
        if(previous is string value && value.Length>0)
        {
            if(bootstrap)return;
            throw new InvalidOperationException("Tài khoản đã kích hoạt. Dùng mục phân quyền để cấp thêm đợt.");
        }
        using var check=Command(c,t,"SELECT 1 FROM admission_intakes WHERE id=$i",("$i",intake));
        if(check.ExecuteScalar() is null)throw new ArgumentException("Không tìm thấy đợt.");
        Execute(c,t,previous is null
            ?"INSERT INTO officer_logins(username,first_intake,invite_digest,expires,password_hash,protected_seed,last_step) VALUES($u,$i,$d,$e,'','',-1)"
            :"UPDATE officer_logins SET first_intake=$i,invite_digest=$d,expires=$e WHERE username=$u AND password_hash=''",
            ("$u",name),("$i",intake),("$d",digest),("$e",expires.ToUnixTimeSeconds()));
        AuditIntake(c,t,intake,actor,"Tạo lời mời",name);t.Commit();
    }
    internal bool ValidInvitation(string name,string digest,DateTimeOffset now)
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        using var cmd=Command(c,t,"SELECT 1 FROM officer_logins WHERE username=$u AND password_hash='' AND invite_digest=$d AND expires>$now",
            ("$u",name),("$d",digest),("$now",now.ToUnixTimeSeconds()));
        bool result=cmd.ExecuteScalar() is not null;t.Commit();return result;
    }
    internal bool ActivateOfficer(string name,string digest,string hash,string seed,long step,DateTimeOffset now)
    {
        using var c=Open();using var t=BeginStore(c);
        using var activate=Command(c,t,"""
            UPDATE officer_logins SET password_hash=$h,protected_seed=$k,last_step=$s,invite_digest='',expires=0
            WHERE username=$u AND password_hash='' AND invite_digest=$d AND expires>$now
            """,("$h",hash),("$k",seed),("$s",step),("$u",name),("$d",digest),("$now",now.ToUnixTimeSeconds()));
        if(activate.ExecuteNonQuery()!=1)return false;
        using var first=Command(c,t,"SELECT first_intake FROM officer_logins WHERE username=$u",("$u",name));
        int intake=Convert.ToInt32(first.ExecuteScalar());
        if(name!="admin")
        {
            SeedPersonalGrants(c,t);
            Execute(c,t,"UPDATE intake_permissions SET enabled=1,revision=revision+1 WHERE officer=$u AND intake_id=$i",
                ("$u",name),("$i",intake));
            AuditIntake(c,t,intake,name,"Nhận quyền theo lời mời",name);
        }
        AuditIntake(c,t,intake,name,"Kích hoạt xác thực hai bước",name);t.Commit();return true;
    }
    private static void SeedPersonalGrants(DbConnection c,DbTransaction t)
        =>Execute(c,t,"""
            INSERT INTO intake_permissions(intake_id,officer,enabled,revision)
            SELECT d.id,u.username,0,1 FROM admission_intakes d CROSS JOIN officer_logins u
            WHERE u.password_hash<>'' AND u.username<>'admin'
            AND NOT EXISTS(SELECT 1 FROM intake_permissions p WHERE p.intake_id=d.id AND p.officer=u.username)
            """);
    internal PersonalLogin? PersonalLoginFor(string name)
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        using var cmd=Command(c,t,"SELECT password_hash,protected_seed FROM officer_logins WHERE username=$u AND password_hash<>''",("$u",name));
        PersonalLogin? row;
        using(var r=cmd.ExecuteReader())row=r.Read()?new(r.GetString(0),r.GetString(1)):null;
        t.Commit();return row;
    }
    internal bool ConsumeTimeStep(string name,long step)
    {
        using var c=Open();using var t=BeginStore(c);
        using var cmd=Command(c,t,"UPDATE officer_logins SET last_step=$s WHERE username=$u AND last_step<$s AND password_hash<>''",
            ("$s",step),("$u",name));
        bool ok=cmd.ExecuteNonQuery()==1;t.Commit();return ok;
    }
    internal void CloseOfficerSession(string name,string sid,string actor)
    {
        _=LoadOrCreate();
        using var c=Open();using var t=BeginStore(c);
        foreach(var lease in Leases(c,t))
            if(lease.Hold.Officer==name && lease.Session==LeaseValue(sid))
            {
                Activity(c,t,lease.Hold,"Kết thúc phiên",reviewClock.GetUtcNow());
                RemoveLease(c,t,lease);
            }
        AuditIntake(c,t,IntakeId,actor,"Kết thúc phiên",name);
        t.Commit();
    }
}
