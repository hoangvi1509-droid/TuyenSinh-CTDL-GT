using System.Data.Common;
using System.Security.Cryptography;

namespace TuyenSinh.Web.Services;

internal sealed class AssistedCode(string value, DateTimeOffset until)
{
    internal string Value {get;}=value;
    internal DateTimeOffset Until {get;}=until;
}

public sealed partial class SqliteWorkspaceStore
{
    private static void EnsureAssistedRecovery(DbConnection c,DbTransaction t,bool server)
    {
        Execute(c,t,server ? """
            IF OBJECT_ID(N'dbo.candidate_recovery',N'U') IS NULL
            CREATE TABLE dbo.candidate_recovery(
                intake_id int NOT NULL, login_key nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL,
                code_hash nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL, expires bigint NOT NULL,
                PRIMARY KEY(intake_id,login_key),
                FOREIGN KEY(intake_id,login_key) REFERENCES dbo.candidate_logins(intake_id,login_key) ON DELETE CASCADE);
            """ : """
            CREATE TABLE IF NOT EXISTS candidate_recovery(
                intake_id INTEGER NOT NULL, login_key TEXT NOT NULL, code_hash TEXT NOT NULL, expires INTEGER NOT NULL,
                PRIMARY KEY(intake_id,login_key),
                FOREIGN KEY(intake_id,login_key) REFERENCES candidate_logins(intake_id,login_key) ON DELETE CASCADE);
            """);
    }

    internal AssistedCode? IssueAssistedCode(System.Security.Claims.ClaimsPrincipal actor,DemoAccounts accounts,
        string username,string identity,bool verified)
    {
        accounts.RequireAdmin(actor);
        accounts.RequireIntake(actor,IntakeId);
        string? key=CandidateLogin.Normalize(username);
        string id=identity.Trim().ToUpperInvariant();
        if(!verified || key is null || !ValidApprovedCode(id))return null;
        EnsureReady();
        using var c=Open();
        using var t=BeginStore(c);
        using var find=Command(c,t,"""
            SELECT r.applicant_id FROM candidate_roster r
            JOIN candidate_logins u ON u.intake_id=r.intake_id AND u.identity_code=r.identity_code
            JOIN candidate_access a ON a.applicant_id=r.applicant_id AND a.phone=r.phone
            WHERE r.intake_id=$i AND u.login_key=$k AND r.identity_code=$id
            """,("$i",IntakeId),("$k",key),("$id",id));
        if(find.ExecuteScalar() is not string applicant)return null;
        var code=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var until=reviewClock.GetUtcNow().AddMinutes(15);
        Execute(c,t,"DELETE FROM candidate_recovery WHERE intake_id=$i AND login_key=$k",
            ("$i",IntakeId),("$k",key));
        Execute(c,t,"INSERT INTO candidate_recovery(intake_id,login_key,code_hash,expires) VALUES($i,$k,$h,$e)",
            ("$i",IntakeId),("$k",key),("$h",HashReceipt(code)),("$e",until.ToUnixTimeSeconds()));
        accounts.RequireAdmin(actor);
        AuditIntake(c,t,IntakeId,actor.Identity!.Name!,"Cấp mã hỗ trợ khôi phục",applicant);
        t.Commit();
        return new(code,until);
    }

    internal CandidateReceipt? RedeemAssistedCode(string username,string code,string password,string confirm)
    {
        var key=CandidateLogin.Normalize(username);
        string raw=code.Trim().ToUpperInvariant();
        if(key is null || raw.Length!=32 || !raw.All(Uri.IsHexDigit) ||
            password.Length is <10 or >128 || password!=confirm)return null;
        var digest=HashReceipt(raw);
        EnsureReady();
        // Check proof before password hashing. The write transaction rechecks expiry and consumes it.
        using(var c=Open())
        using(var t=BeginStore(c,readOnly:true))
        {
            using var valid=Command(c,t,"""
                SELECT 1 FROM candidate_recovery
                WHERE intake_id=$i AND login_key=$k AND code_hash=$h AND expires>$now
                """,("$i",IntakeId),("$k",key),("$h",digest),("$now",reviewClock.GetUtcNow().ToUnixTimeSeconds()));
            if(valid.ExecuteScalar() is null)return null;
            t.Commit();
        }
        var row=ReadCredential(key,null);
        if(row is null || CandidateLogin.Matches(key,row.Hash,password))return null;
        return ReplaceCredentials(row,password,confirm,"Khôi phục bằng mã hỗ trợ",digest);
    }
}
