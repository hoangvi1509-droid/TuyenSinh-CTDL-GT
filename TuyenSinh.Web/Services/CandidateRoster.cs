using System.Data.Common;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record ApprovedCandidate(string IdentityCode,string Phone);
public sealed record CandidateInvitation(string IdentityCode,string Phone,string Code,DateTimeOffset Expires);
public sealed record RosterEntry(string IdentityCode,string Phone,DateTimeOffset Expires,bool Activated);

/// <summary>Only synthetic, pre-approved identities. The database—not the browser—owns the identity binding.</summary>
public sealed partial class SqliteWorkspaceStore
{
    public const int RosterLimit=500;
    private static void EnsureCandidateRoster(DbConnection c,DbTransaction t,bool server)
    {
        Execute(c,t,server?"""
            IF OBJECT_ID(N'dbo.candidate_roster',N'U') IS NULL
            CREATE TABLE dbo.candidate_roster(
                intake_id int NOT NULL REFERENCES dbo.admission_intakes(id),
                identity_code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
                phone nvarchar(10) NOT NULL, invite_hash nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL UNIQUE,
                expires bigint NOT NULL, applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 NULL,
                PRIMARY KEY(intake_id,identity_code));
            """:"""
            CREATE TABLE IF NOT EXISTS candidate_roster(
                intake_id INTEGER NOT NULL REFERENCES admission_intakes(id),
                identity_code TEXT NOT NULL, phone TEXT NOT NULL,
                invite_hash TEXT NOT NULL UNIQUE CHECK(length(invite_hash)=64),
                expires INTEGER NOT NULL, applicant_id TEXT NULL,
                PRIMARY KEY(intake_id,identity_code));
            """);
        EnsureCandidateLogins(c,t,server);
    }

    public static bool ValidApprovedCode(string value) =>
        value.Length is >=8 and <=64 && Regex.IsMatch(value,@"^CC-MAU-[A-Z0-9-]+\z",RegexOptions.CultureInvariant);

    internal List<CandidateInvitation> IssueCandidateInvites(IReadOnlyList<ApprovedCandidate> approved,string actor,bool replaceUnused=false)
    {
        if(approved.Count is <1 or >RosterLimit)throw new ArgumentException("Danh sách phải có từ 1 đến 500 dòng.");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in approved)
            if(!ValidApprovedCode(row.IdentityCode) || !RegistrationRules.IsDemoPhone(row.Phone) || !seen.Add(row.IdentityCode))
                throw new ArgumentException("Có mã căn cước mẫu hoặc số điện thoại mẫu không hợp lệ, hoặc mã trùng trong danh sách.");
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        using var count=Command(c,t,"SELECT COUNT(*) FROM candidate_roster WHERE intake_id=$i",("$i",IntakeId));
        int total=Convert.ToInt32(count.ExecuteScalar());
        var existing=ReadWorkspace(c,t).Workspace;
        var result=new List<CandidateInvitation>();
        var expires=reviewClock.GetUtcNow().AddDays(7);
        foreach(var row in approved)
        {
            using var find=Command(c,t,"SELECT applicant_id FROM candidate_roster WHERE intake_id=$i AND identity_code=$id",("$i",IntakeId),("$id",row.IdentityCode));
            var prior=find.ExecuteScalar();
            if(prior is string || (prior is not null && !replaceUnused))
                throw new InvalidOperationException("Có mã đã được cấp hoặc đã kích hoạt. Không ghi đè hồ sơ đã kích hoạt.");
            if(prior is null && existing.All().Any(a=>a.Registration?.Form2026?.Identity==row.IdentityCode))
                throw new InvalidOperationException("Mã đã có trong kho hồ sơ hiện tại. Kiểm tra và đối chiếu thủ công.");
            if(prior is null && ++total>RosterLimit)throw new InvalidOperationException("Đã đạt giới hạn 500 thí sinh được duyệt trong đợt demo.");
            string secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            string digest=HashReceipt(secret);
            using var write=Command(c,t,prior is null
                ?"INSERT INTO candidate_roster(intake_id,identity_code,phone,invite_hash,expires,applicant_id) VALUES($i,$id,$p,$h,$e,NULL)"
                :"UPDATE candidate_roster SET phone=$p,invite_hash=$h,expires=$e WHERE intake_id=$i AND identity_code=$id AND applicant_id IS NULL",
                ("$i",IntakeId),("$id",row.IdentityCode),("$p",row.Phone),("$h",digest),("$e",expires.ToUnixTimeSeconds()));
            if(write.ExecuteNonQuery()!=1)throw new InvalidOperationException("Danh sách vừa thay đổi; tải lại trước khi cấp mã.");
            result.Add(new(row.IdentityCode,row.Phone,secret,expires));
        }
        AuditIntake(c,t,IntakeId,actor,replaceUnused?"Cấp/cấp lại mã thí sinh":"Cấp mã thí sinh",result.Count+" mã; không ghi khóa bí mật");
        t.Commit();return result;
    }

    internal List<RosterEntry> CandidateRoster()
    {
        EnsureReady();using var c=Open();using var t=BeginStore(c,readOnly:true);
        var rows=new List<RosterEntry>();
        using(var cmd=Command(c,t,"SELECT identity_code,phone,expires,applicant_id FROM candidate_roster WHERE intake_id=$i ORDER BY identity_code",("$i",IntakeId)))
        using(var r=cmd.ExecuteReader())while(r.Read())
            rows.Add(new(r.GetString(0),r.GetString(1),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2)),!r.IsDBNull(3)));
        t.Commit();return rows;
    }

    internal string ValidateCandidateInvitation(string raw,string phone) =>
        TryValidateCandidateInvitation(raw,phone) ?? throw new InvalidOperationException("Mã kích hoạt hoặc thông tin chưa hợp lệ.");

    internal string? TryValidateCandidateInvitation(string raw,string phone)
    {
        string code=raw.Trim().ToUpperInvariant();
        if(code.Length!=32 || !code.All(Uri.IsHexDigit) || !RegistrationRules.IsDemoPhone(phone))
            return null;
        string digest=HashReceipt(code);
        EnsureReady();using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireWindow(c,t);
        if(FindAvailableInvite(c,t,digest,phone) is null)
            return null;
        t.Commit();return digest;
    }

    private string? FindAvailableInvite(DbConnection c,DbTransaction t,string digest,string phone)
    {
        using var cmd=Command(c,t,"SELECT identity_code FROM candidate_roster WHERE intake_id=$i AND phone=$p AND invite_hash=$h AND expires>$now AND applicant_id IS NULL",
            ("$i",IntakeId),("$p",phone),("$h",digest),("$now",reviewClock.GetUtcNow().ToUnixTimeSeconds()));
        return cmd.ExecuteScalar() as string;
    }

    internal CandidateReceipt RedeemCandidateInvitation(string digest,string phone) =>
        TryRedeemCandidateInvitation(digest,phone) ?? throw new InvalidOperationException("Mã kích hoạt hoặc thông tin chưa hợp lệ.");

    internal CandidateReceipt? TryRedeemCandidateInvitation(string digest,string phone,CandidateLogin? login=null)
    {
        EnsureReady();using var c=Open();using var t=BeginStore(c);
        RequireWindow(c,t);
        string? id=FindAvailableInvite(c,t,digest,phone);
        if(id is null)return null;
        if(login is not null)
        {
            using var exists=Command(c,t,"SELECT 1 FROM candidate_logins WHERE intake_id=$i AND login_key=$k",
                ("$i",IntakeId),("$k",login.Key));
            if(exists.ExecuteScalar() is not null)return null;
            using var save=Command(c,t,"""
                INSERT INTO candidate_logins(intake_id,identity_code,login_key,password_hash)
                VALUES($i,$id,$k,$hash)
                """,("$i",IntakeId),("$id",id),("$k",login.Key),("$hash",login.Hash));
            save.ExecuteNonQuery();
        }
        // No second candidate_access row is committed if another request wins the same invitation.
        var ticket=CreateAccess(c,t,phone);
        using var consume=Command(c,t,"UPDATE candidate_roster SET applicant_id=$a WHERE intake_id=$i AND identity_code=$id AND invite_hash=$h AND applicant_id IS NULL AND expires>$now",
            ("$a",ticket.Identity.ApplicantId),("$i",IntakeId),("$id",id),("$h",digest),("$now",reviewClock.GetUtcNow().ToUnixTimeSeconds()));
        if(consume.ExecuteNonQuery()!=1)return null; // Disposing the uncommitted transaction rolls back CreateAccess.
        AuditIntake(c,t,IntakeId,"thí sinh","Kích hoạt hồ sơ",ticket.Identity.ApplicantId);
        t.Commit();return ticket;
    }

    private string? ApprovedIdentity(DbConnection c,DbTransaction t,CandidateIdentity own)
    {
        using var cmd=Command(c,t,"SELECT identity_code FROM candidate_roster WHERE intake_id=$i AND applicant_id=$a AND phone=$p",
            ("$i",IntakeId),("$a",own.ApplicantId),("$p",own.Phone));
        return cmd.ExecuteScalar() as string;
    }
    internal string? ApprovedIdentity(CandidateIdentity own)
    {
        EnsureReady();using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrant(c,t,own);string? code=ApprovedIdentity(c,t,own);t.Commit();return code;
    }
    private void RequireApprovedIdentity(DbConnection c,DbTransaction t,CandidateIdentity own,string? code)
    {
        if(ApprovedIdentity(c,t,own) is string approved && !string.Equals(approved,code,StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Mã căn cước trong phiếu phải khớp danh sách đã được duyệt.");
    }
}
