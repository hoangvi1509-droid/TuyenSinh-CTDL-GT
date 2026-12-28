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

    internal CandidateIdentity? AuthenticateCandidate(string username, string password)
    {
        var key = CandidateLogin.Normalize(username);
        if (key is null || password.Length is < 10 or > 128) return null;
        EnsureReady();
        string? hash = null;
        CandidateIdentity? own = null;
        using (var c = Open())
        using (var t = BeginStore(c,readOnly:true))
        {
            using var cmd = Command(c,t,"""
                SELECT a.applicant_id,a.phone,u.password_hash
                FROM candidate_logins u JOIN candidate_roster r
                  ON r.intake_id=u.intake_id AND r.identity_code=u.identity_code
                JOIN candidate_access a ON a.applicant_id=r.applicant_id AND a.phone=r.phone
                WHERE u.intake_id=$i AND u.login_key=$k
                """,("$i",IntakeId),("$k",key));
            using (var reader = cmd.ExecuteReader())
            {
                if (reader.Read())
                {
                    own = new(reader.GetString(0),reader.GetString(1));
                    hash = reader.GetString(2);
                }
            }
            t.Commit();
        }
        return CandidateLogin.Matches(key,hash,password) ? own : null;
    }
}
