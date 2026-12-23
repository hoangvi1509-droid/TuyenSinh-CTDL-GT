using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace TuyenSinh.Web.Services;

public static class AdmissionRoles
{
    public const string Candidate = "Candidate", Staff = "Staff", Admin = "Admin";
    public const string StaffOrAdmin = Staff + "," + Admin;
    public const string SessionClaim = "admission_session";
    /// <summary>Applicant IDs starting with HS-TS belong to candidate accounts (built-in or signed up).
    /// Staff cannot create or edit them, so a record always has exactly one owner.</summary>
    public const string CandidatePrefix = "HS-TS";
    public static bool IsReservedId(string id) => TuyenSinh.Core.AdmissionWorkspace.NormalizeId(id).StartsWith(CandidatePrefix, StringComparison.Ordinal);
}
public sealed record CandidateIdentity(string ApplicantId, string Phone);
/// <summary>What an admin sees in the account list. Never includes the password hash.</summary>
public sealed record AccountSummary(string Name, string Role, string DisplayName, string? ApplicantId, DateTimeOffset? Created, bool Active, bool BuiltIn);

/// <summary>Accounts for a local teaching demo. The four sample accounts are fixed in code; candidates can sign up
/// and an admin can create staff accounts, which are stored (hash only) in SQLite when a store is given.
/// Sessions are server-side, bounded, revoked on logout or lock, and invalidated by process restart.
/// No real identity verification.</summary>
public sealed class DemoAccounts
{
    private sealed class Account(string name, string role, byte[] salt, byte[] hash, CandidateIdentity? candidate, string displayName, DateTimeOffset? created, bool builtIn)
    {
        public string Name { get; } = name;
        public string Role { get; } = role;
        public byte[] Salt { get; } = salt;
        public byte[] Hash { get; } = hash;
        public CandidateIdentity? Candidate { get; } = candidate;
        public string DisplayName { get; } = displayName;
        public DateTimeOffset? Created { get; } = created;
        public bool BuiltIn { get; } = builtIn;
        public bool Active { get; set; } = true;
    }
    private sealed record Session(string Id, Account Account, DateTimeOffset Until);
    private readonly List<Account> accounts = new();
    private readonly List<Session> sessions = new();
    private readonly object gate = new();
    private readonly TimeProvider clock;
    private readonly SqliteWorkspaceStore? store;
    public static readonly TimeSpan SessionDuration = TimeSpan.FromMinutes(30);
    /// <summary>Upper bound for a local demo, so sign-up cannot grow the store without limit.</summary>
    public const int MaxAccounts = 500;
    /// <summary>Signed-up candidates get the third fictitious demo number; no real phone number is ever collected.</summary>
    public const string SignUpPhone = "0900000003";
    private static readonly Regex NamePattern = new("^[a-z0-9][a-z0-9._-]{2,31}$", RegexOptions.CultureInvariant);

    public DemoAccounts() : this(TimeProvider.System) { }
    public DemoAccounts(TimeProvider clock) : this(clock, null) { }
    public DemoAccounts(TimeProvider clock, SqliteWorkspaceStore? store)
    {
        this.clock = clock;
        this.store = store;
        AddBuiltIn("thisinh01", AdmissionRoles.Candidate, "ThiSinh01!Demo", new("HS-TS01", "0900000001"), "Thí sinh mẫu 01");
        AddBuiltIn("thisinh02", AdmissionRoles.Candidate, "ThiSinh02!Demo", new("HS-TS02", "0900000002"), "Thí sinh mẫu 02");
        AddBuiltIn("canbo", AdmissionRoles.Staff, "CanBo!Demo22", null, "Cán bộ mẫu");
        AddBuiltIn("admin", AdmissionRoles.Admin, "QuanTri!Demo22", null, "Quản trị viên mẫu");
        if (store is null) return;
        foreach (var s in store.LoadAccounts())
        {
            if (Find(s.Name) is not null || s.Role is not (AdmissionRoles.Candidate or AdmissionRoles.Staff)) continue;
            CandidateIdentity? candidate = s.Role == AdmissionRoles.Candidate && s.ApplicantId is not null ? new(s.ApplicantId, s.Phone ?? SignUpPhone) : null;
            DateTimeOffset? created = DateTimeOffset.TryParse(s.CreatedUtc, out var at) ? at : null;
            accounts.Add(new(s.Name, s.Role, s.Salt, s.Hash, candidate, s.DisplayName, created, false) { Active = s.Active });
        }
    }
    private static byte[] Derive(string password, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);
    private void AddBuiltIn(string name, string role, string password, CandidateIdentity? candidate, string displayName)
    {
        byte[] salt=RandomNumberGenerator.GetBytes(16);
        accounts.Add(new(name,role,salt,Derive(password,salt),candidate,displayName,null,true));
    }
    private Account? Find(string name) { foreach (var a in accounts) if (a.Name == name) return a; return null; }
    public static string NormalizeName(string? name) => (name ?? "").Trim().ToLowerInvariant();

    public ClaimsPrincipal? SignIn(string name, string password)
    {
        if(name.Length>64 || password.Length>128) return null;
        Account? account;
        lock(gate) account=Find(NormalizeName(name));
        // Perform the same derivation for unknown names to reduce timing differences.
        var check=account ?? accounts[0];
        var actual=Derive(password,check.Salt);
        bool valid=CryptographicOperations.FixedTimeEquals(actual,check.Hash);
        CryptographicOperations.ZeroMemory(actual);
        if(account is null || !valid)return null;
        lock(gate)
        {
            if(!account.Active)return null;
            var now=clock.GetUtcNow();
            sessions.RemoveAll(s=>s.Until<=now);
            if(sessions.Count>=64)return null;
            string sid=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            sessions.Add(new(sid,account,now+SessionDuration));
            return new(new ClaimsIdentity(new[] {new Claim(ClaimTypes.NameIdentifier,account.Name),new Claim(ClaimTypes.Name,account.Name),new Claim(ClaimTypes.Role,account.Role),new Claim(AdmissionRoles.SessionClaim,sid)},"DemoCookie"));
        }
    }

    // ---- Sign-up (candidates) and staff accounts (admin only)

    /// <summary>Checks a new account's fields. Messages are shown to the person filling in the form.</summary>
    public static void ValidateNewAccount(string name, string displayName, string password, string confirm)
    {
        if (!NamePattern.IsMatch(name))
            throw new ArgumentException("Tên đăng nhập dài 3–32 ký tự, chỉ gồm chữ thường không dấu, số và các dấu . _ - (không bắt đầu bằng dấu).");
        string display = displayName.Trim();
        if (display.Length is < 2 or > 100) throw new ArgumentException("Họ tên dài từ 2 đến 100 ký tự.");
        foreach (char c in display) if (char.IsControl(c) || c is '<' or '>') throw new ArgumentException("Họ tên chứa ký tự không hợp lệ.");
        if (password.Length is < 8 or > 128) throw new ArgumentException("Mật khẩu cần từ 8 đến 128 ký tự.");
        bool letter = false, digit = false;
        foreach (char c in password) { if (char.IsLetter(c)) letter = true; if (char.IsDigit(c)) digit = true; }
        if (!letter || !digit) throw new ArgumentException("Mật khẩu cần có cả chữ và số.");
        if (password.Contains(name, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Mật khẩu không được chứa tên đăng nhập.");
        if (password != confirm) throw new ArgumentException("Mật khẩu nhập lại không khớp.");
    }
    private Account Create(string name, string role, string displayName, string password, string confirm)
    {
        name = NormalizeName(name);
        ValidateNewAccount(name, displayName, password, confirm);
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Derive(password, salt);
        lock (gate)
        {
            if (Find(name) is not null) throw new InvalidOperationException("Tên đăng nhập đã có người dùng. Hãy chọn tên khác.");
            if (accounts.Count >= MaxAccounts) throw new InvalidOperationException("Đã đạt giới hạn số tài khoản của bản mô phỏng.");
            CandidateIdentity? candidate = role == AdmissionRoles.Candidate ? new(NextApplicantId(), SignUpPhone) : null;
            var now = clock.GetUtcNow();
            var account = new Account(name, role, salt, hash, candidate, displayName.Trim(), now, false);
            store?.AddAccount(new(name, role, account.DisplayName, salt, hash, candidate?.ApplicantId, candidate?.Phone, now.ToString("O"), true));
            accounts.Add(account);
            return account;
        }
    }
    /// <summary>Next free applicant ID for a new candidate: HS-TS003, HS-TS004, … Never reuses an ID held by an account
    /// or by a record already in the workspace. Caller holds the lock.</summary>
    private string NextApplicantId()
    {
        int next = 3;
        foreach (var a in accounts)
            if (a.Candidate?.ApplicantId is string id && id.StartsWith(AdmissionRoles.CandidatePrefix, StringComparison.Ordinal)
                && int.TryParse(id.AsSpan(AdmissionRoles.CandidatePrefix.Length), out int n) && n >= next) next = n + 1;
        var workspace = store?.LoadOrCreate().Workspace;
        for (; next < 1000; next++)
        {
            string id = $"{AdmissionRoles.CandidatePrefix}{next:000}";
            if (workspace?.Find(id) is null) return id;
        }
        throw new InvalidOperationException("Đã hết mã hồ sơ cho tài khoản thí sinh mới.");
    }
    /// <summary>Self sign-up for a candidate. Returns the applicant ID and demo phone bound to the new account.</summary>
    public CandidateIdentity RegisterCandidate(string name, string displayName, string password, string confirm)
        => Create(name, AdmissionRoles.Candidate, displayName, password, confirm).Candidate!;
    /// <summary>Admin creates an admissions staff account. Staff cannot sign up themselves.</summary>
    public void CreateStaff(ClaimsPrincipal admin, string name, string displayName, string password)
    {
        RequireAdmin(admin);
        Create(name, AdmissionRoles.Staff, displayName, password, password);
    }
    /// <summary>Admin locks or unlocks a signed-up or admin-created account. Locking signs it out at once; records are kept.</summary>
    public void SetActive(ClaimsPrincipal admin, string name, bool active)
    {
        RequireAdmin(admin);
        name = NormalizeName(name);
        lock (gate)
        {
            var account = Find(name) ?? throw new InvalidOperationException("Không tìm thấy tài khoản.");
            if (account.BuiltIn) throw new InvalidOperationException("Không khóa được tài khoản mẫu có sẵn.");
            if (account.Active == active) return;
            store?.SetAccountActive(name, active);
            account.Active = active;
            if (!active) sessions.RemoveAll(s => s.Account == account);
        }
    }
    public List<AccountSummary> List(ClaimsPrincipal admin)
    {
        RequireAdmin(admin);
        lock (gate)
        {
            var result = new List<AccountSummary>();
            foreach (var a in accounts) result.Add(new(a.Name, a.Role, a.DisplayName, a.Candidate?.ApplicantId, a.Created, a.Active, a.BuiltIn));
            return result;
        }
    }
    /// <summary>A readable random password for a new staff account: 12 characters, letters and digits, no look-alikes.</summary>
    public static string GeneratePassword()
    {
        const string letters = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ", digits = "23456789";
        return RandomNumberGenerator.GetString(letters, 1) + RandomNumberGenerator.GetString(letters + digits, 9) + RandomNumberGenerator.GetString(digits, 2);
    }

    // ---- Session checks (unchanged behaviour; a locked account no longer counts as active)
    private Account? ActiveAccount(ClaimsPrincipal user)
    {
        if(user.Identity?.IsAuthenticated!=true)return null;
        string? sid=user.FindFirstValue(AdmissionRoles.SessionClaim), name=user.FindFirstValue(ClaimTypes.NameIdentifier);
        if(sid is null || name is null)return null;
        lock(gate)
        {
            var now=clock.GetUtcNow();
            sessions.RemoveAll(s=>s.Until<=now);
            foreach(var s in sessions) if(s.Id==sid && s.Account.Name==name && s.Account.Active && user.IsInRole(s.Account.Role))return s.Account;
            return null;
        }
    }
    public bool IsActive(ClaimsPrincipal user)=>ActiveAccount(user) is not null;
    /// <summary>Re-checks the signed-in person's own password (step 1 of the two-step confirmation before an OTP).
    /// Replaces the old fixed demo password, which proved nothing about who was submitting.</summary>
    public bool VerifyPassword(ClaimsPrincipal user, string password)
    {
        var account=ActiveAccount(user);
        if(account is null || password.Length is 0 or > 128)return false;
        var actual=Derive(password,account.Salt);
        bool valid=CryptographicOperations.FixedTimeEquals(actual,account.Hash);
        CryptographicOperations.ZeroMemory(actual);
        return valid;
    }
    public void Revoke(ClaimsPrincipal user)
    {
        string? sid=user.FindFirstValue(AdmissionRoles.SessionClaim);
        lock(gate) sessions.RemoveAll(s=>s.Id==sid);
    }
    public bool IsAdmin(ClaimsPrincipal user)=>ActiveAccount(user)?.Role==AdmissionRoles.Admin;
    public void RequireStaff(ClaimsPrincipal user)
    {
        if(ActiveAccount(user)?.Role is not (AdmissionRoles.Staff or AdmissionRoles.Admin))throw new UnauthorizedAccessException("Phiên cán bộ không hợp lệ. Hãy đăng nhập lại.");
    }
    public void RequireAdmin(ClaimsPrincipal user)
    {
        if(!IsAdmin(user))throw new UnauthorizedAccessException("Chỉ quản trị viên được thực hiện thao tác này.");
    }
    public CandidateIdentity RequireCandidate(ClaimsPrincipal user)
        => ActiveAccount(user)?.Candidate ?? throw new UnauthorizedAccessException("Phiên thí sinh không hợp lệ. Hãy đăng nhập lại.");
    public void RequireDocument(ClaimsPrincipal user,string id,bool staffOnly=false)
    {
        var a=ActiveAccount(user);
        if(a?.Role is AdmissionRoles.Admin or AdmissionRoles.Staff)return;
        if(!staffOnly && a?.Candidate is CandidateIdentity candidate && candidate.ApplicantId==id)return;
        throw new UnauthorizedAccessException("Không có quyền truy cập chứng từ này.");
    }
}

/// <summary>Revalidate server circuits after logout or expiry, not only the initial HTTP request.</summary>
public sealed class DemoRevalidatingStateProvider(ILoggerFactory logger, DemoAccounts accounts)
    : RevalidatingServerAuthenticationStateProvider(logger)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromSeconds(5);
    protected override Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state,CancellationToken cancellationToken)
        => Task.FromResult(accounts.IsActive(state.User));
}
