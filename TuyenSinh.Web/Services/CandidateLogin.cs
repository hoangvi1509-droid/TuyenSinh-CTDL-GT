using Microsoft.AspNetCore.Identity;
using System.Data.Common;
using System.Text.RegularExpressions;

namespace TuyenSinh.Web.Services;

internal sealed class CandidateLogin
{
    private static readonly PasswordHasher<string> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword("", Guid.NewGuid().ToString());
    internal string Key { get; }
    internal string Hash { get; }

    private CandidateLogin(string key, string password)
    {
        Key = key;
        Hash = Hasher.HashPassword(key, password);
    }

    internal static string? Normalize(string name)
    {
        string key = name.Trim();
        return Regex.IsMatch(key, @"\A[a-zA-Z0-9][a-zA-Z0-9._-]{3,31}\z")
            ? key.ToLowerInvariant() : null;
    }

    internal static CandidateLogin? Create(string name, string password, string confirm)
    {
        var key = Normalize(name);
        if (key is null || password.Length is < 10 or > 128 ||
            string.IsNullOrWhiteSpace(password) || password != confirm) return null;
        return new CandidateLogin(key, password);
    }

    internal static bool Matches(string key, string? hash, string password)
    {
        var result = Hasher.VerifyHashedPassword(key, hash ?? DummyHash, password);
        return hash != null && result != PasswordVerificationResult.Failed;
    }
}

public sealed partial class SqliteWorkspaceStore
{
    // One username per intake. Removing the demo roster also removes its logins.
    private static void EnsureCandidateLogins(DbConnection c, DbTransaction t, bool server)
    {
        Execute(c,t,server ? """
            IF OBJECT_ID(N'dbo.candidate_logins', N'U') IS NULL
            CREATE TABLE dbo.candidate_logins(
                intake_id int NOT NULL,
                identity_code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
                login_key nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL,
                password_hash nvarchar(512) NOT NULL,
                PRIMARY KEY(intake_id,login_key), UNIQUE(intake_id,identity_code),
                FOREIGN KEY(intake_id,identity_code) REFERENCES dbo.candidate_roster(intake_id,identity_code) ON DELETE CASCADE);
            """ : """
            CREATE TABLE IF NOT EXISTS candidate_logins(
                intake_id INTEGER NOT NULL, identity_code TEXT NOT NULL,
                login_key TEXT NOT NULL, password_hash TEXT NOT NULL,
                PRIMARY KEY(intake_id,login_key), UNIQUE(intake_id,identity_code),
                FOREIGN KEY(intake_id,identity_code) REFERENCES candidate_roster(intake_id,identity_code) ON DELETE CASCADE);
            """);
        EnsureAssistedRecovery(c,t,server);
    }

    internal (string Digest, string Phone)? InvitationForSignup(string raw)
    {
        string code = raw.Trim().ToUpperInvariant();
        if (code.Length != 32 || !code.All(Uri.IsHexDigit)) return null;
        string digest = HashReceipt(code);
        EnsureReady();
        using var c = Open();
        using var t = BeginStore(c,readOnly:true);
        RequireWindow(c,t);
        using var cmd = Command(c,t,"""
            SELECT phone FROM candidate_roster
            WHERE intake_id=$i AND invite_hash=$h AND expires>$now AND applicant_id IS NULL
            """,("$i",IntakeId),("$h",digest),("$now",reviewClock.GetUtcNow().ToUnixTimeSeconds()));
        var phone = cmd.ExecuteScalar() as string;
        t.Commit();
        return phone is null ? null : (digest, phone);
    }

    private sealed record Credential(CandidateIdentity Owner, string Key, string Hash, string ReceiptHash);

    private Credential? ReadCredential(string? key, CandidateIdentity? owner)
    {
        EnsureReady();
        using var c=Open();
        using var t=BeginStore(c,readOnly:true);
        string filter=owner is null ? "u.login_key=$value" : "a.applicant_id=$value";
        using var cmd=Command(c,t,"""
            SELECT a.applicant_id,a.phone,u.login_key,u.password_hash,a.receipt_hash
            FROM candidate_logins u JOIN candidate_roster r
              ON r.intake_id=u.intake_id AND r.identity_code=u.identity_code
            JOIN candidate_access a ON a.applicant_id=r.applicant_id AND a.phone=r.phone
            WHERE u.intake_id=$i AND
            """ + " " + filter,("$i",IntakeId),("$value",owner?.ApplicantId ?? key!));
        Credential? result=null;
        using(var reader=cmd.ExecuteReader())
        {
            if(reader.Read())
                result=new(new(reader.GetString(0),reader.GetString(1)),reader.GetString(2),reader.GetString(3),reader.GetString(4));
        }
        t.Commit();
        return owner is null || result?.Owner==owner ? result : null;
    }

    internal CandidateIdentity? AuthenticateCandidate(string username, string password)
        => AuthenticateCandidate(username,password,out _);

    internal CandidateIdentity? AuthenticateCandidate(string username,string password,out string? stamp)
    {
        stamp=null;
        var key=CandidateLogin.Normalize(username);
        if(key is null || password.Length is < 10 or > 128)return null;
        var row=ReadCredential(key,null);
        if(!CandidateLogin.Matches(key,row?.Hash,password) || row is null)return null;
        stamp=row.ReceiptHash;
        return row.Owner;
    }

    // A rotation between checking the credentials and registering the session
    // must not allow an in-flight login with an obsolete password or backup code.
    internal bool CurrentCandidateStamp(CandidateIdentity owner,string stamp)
    {
        using var c=Open();
        using var t=BeginStore(c,readOnly:true);
        using var cmd=Command(c,t,"SELECT 1 FROM candidate_access WHERE applicant_id=$a AND receipt_hash=$h",
            ("$a",owner.ApplicantId),("$h",stamp));
        bool current=cmd.ExecuteScalar() is not null;
        t.Commit();
        return current;
    }

    internal string? CandidateUsername(CandidateIdentity owner)=>ReadCredential(null,owner)?.Key;

    internal CandidateReceipt? ChangeCandidatePassword(CandidateIdentity owner,string current,string password,string confirm)
    {
        if(current.Length is < 10 or > 128 || password==current)return null;
        var row=ReadCredential(null,owner);
        if(row is null || !CandidateLogin.Matches(row.Key,row.Hash,current))return null;
        return ReplaceCredentials(row,password,confirm,"Đổi mật khẩu thí sinh");
    }

    internal CandidateReceipt? RecoverCandidatePassword(string username,string receipt,string password,string confirm)
    {
        var key=CandidateLogin.Normalize(username);
        if(key is null || password.Length is <10 or >128 || password!=confirm)return null;
        var owner=ResolveCandidateAccess(receipt,out var stamp);
        if(owner is null)return null;
        var row=ReadCredential(null,owner);
        // Only the current private lookup code is a proof. No public ID, simulated OTP or activation code.
        if(row is null || row.Key!=key || row.ReceiptHash!=stamp || CandidateLogin.Matches(key,row.Hash,password))
            return null;
        return ReplaceCredentials(row,password,confirm,"Khôi phục tài khoản thí sinh");
    }

    private CandidateReceipt? ReplaceCredentials(Credential row,string password,string confirm,string action,string? assistedDigest=null)
    {
        var replacement=CandidateLogin.Create(row.Key,password,confirm);
        if(replacement is null)return null;
        string secret=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
        using var c=Open();
        using var t=BeginStore(c);
        if(assistedDigest is null)
        {
            Execute(c,t,"DELETE FROM candidate_recovery WHERE intake_id=$i AND login_key=$k",
                ("$i",IntakeId),("$k",row.Key));
        }
        else
        {
            using var consume=Command(c,t,"""
                DELETE FROM candidate_recovery
                WHERE intake_id=$i AND login_key=$k AND code_hash=$h AND expires>$now
                """,("$i",IntakeId),("$k",row.Key),("$h",assistedDigest),("$now",reviewClock.GetUtcNow().ToUnixTimeSeconds()));
            if(consume.ExecuteNonQuery()!=1)return null;
        }
        // Compare-and-swap prevents two concurrent changes from using the same proof.
        using var change=Command(c,t,"""
            UPDATE candidate_access SET receipt_hash=$new
            WHERE applicant_id=$a AND phone=$p AND receipt_hash=$prior
            """,("$new",HashReceipt(secret)),("$a",row.Owner.ApplicantId),("$p",row.Owner.Phone),("$prior",row.ReceiptHash));
        if(change.ExecuteNonQuery()!=1)return null;
        using var login=Command(c,t,"""
            UPDATE candidate_logins SET password_hash=$new
            WHERE intake_id=$i AND login_key=$key AND password_hash=$prior
              AND identity_code IN (SELECT identity_code FROM candidate_roster WHERE intake_id=$i AND applicant_id=$a)
            """,("$new",replacement.Hash),("$i",IntakeId),("$key",row.Key),("$prior",row.Hash),("$a",row.Owner.ApplicantId));
        if(login.ExecuteNonQuery()!=1)return null;
        AuditIntake(c,t,IntakeId,"thí sinh",action,row.Owner.ApplicantId);
        t.Commit();
        return new(row.Owner,secret);
    }
}
