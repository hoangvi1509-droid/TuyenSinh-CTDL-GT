using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace TuyenSinh.Web.Services;

public static class AdmissionRoles
{
    public const string Candidate = "Candidate", Staff = "Staff", Admin = "Admin";
    public const string StaffOrAdmin = Staff + "," + Admin;
    public const string SessionClaim = "admission_session";
    public static bool IsReservedId(string id) { var key=TuyenSinh.Core.AdmissionWorkspace.NormalizeId(id); return key is "HS-TS01" or "HS-TS02" || key.StartsWith("WEB-",StringComparison.Ordinal); }
}
public sealed record CandidateIdentity(string ApplicantId, string Phone);

/// <summary>Local training accounts and optional individual accounts. Sessions are server-side,
/// bounded, revoked on logout and invalidated by process restart. No real identity verification.</summary>
public sealed partial class DemoAccounts
{
    private sealed record Account(string Name, string Role, byte[] Salt, byte[] Hash);
    private sealed record Session(string Id, string Name, string Role, CandidateIdentity? Candidate, DateTimeOffset Until,int Intake,long GrantVersion,string Device="")
    {
        public Guid Reference {get;}=Guid.NewGuid();
        public long NoticesRead {get;set;}
    }
    private readonly List<Account> accounts = new();
    private readonly List<Session> sessions = new();
    private readonly object gate = new();
    private readonly TimeProvider clock;
    private readonly SqliteWorkspaceStore? permissions;
    public static readonly TimeSpan SessionDuration = TimeSpan.FromMinutes(30);
    public DemoAccounts() : this(TimeProvider.System) { }
    public DemoAccounts(TimeProvider clock,SqliteWorkspaceStore? permissions=null)
    {
        this.permissions=permissions;
        this.clock = clock;
        Add("canbo", AdmissionRoles.Staff, "CanBo!Demo22");
        Add("canbo2", AdmissionRoles.Staff, "CanBo2!Demo22");
        Add("admin", AdmissionRoles.Admin, "QuanTri!Demo22");
    }
    private static byte[] Derive(string password, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);
    private void Add(string name, string role, string password)
    {
        byte[] salt=RandomNumberGenerator.GetBytes(16);
        accounts.Add(new(name,role,salt,Derive(password,salt)));
    }
    public ClaimsPrincipal? SignIn(string name, string password,int intake=0,string otp="")
    {
        if(name.Length>64 || password.Length>128) return null;
        string login=LoginName(name);
        if(PersonalOnly || OfficerName(login))return PersonalSignIn(login,password,intake,otp);
        Account? account=null;
        foreach(var a in accounts) if(a.Name==name.Trim().ToLowerInvariant()) {account=a;break;}
        // Perform the same derivation for unknown names to reduce timing differences.
        var check=account ?? accounts[0];
        var actual=Derive(password,check.Salt);
        bool valid=CryptographicOperations.FixedTimeEquals(actual,check.Hash);
        CryptographicOperations.ZeroMemory(actual);
        if(account is null || !valid)return null;
        long grantVersion=0;
        if(account.Role==AdmissionRoles.Staff && permissions is not null)
        {
            if(AllowedVersion(intake,account.Name) is not long revision)return null;
            grantVersion=revision;
        }
        return CreateSession(account.Name,account.Role,null,intake,grantVersion);
    }
    internal void ForgetCandidateSessions(CandidateIdentity owner,int intake)
    {
        lock(gate)sessions.RemoveAll(s=>s.Intake==intake && s.Candidate==owner);
    }

    public ClaimsPrincipal? OpenCandidateSession(CandidateIdentity own,int intake=0,string agent="")
        => CreateSession(own.ApplicantId,AdmissionRoles.Candidate,own,intake,device:DescribeDevice(agent));
    private ClaimsPrincipal? CreateSession(string name,string role,CandidateIdentity? own,int intake,long grantVersion=0,string device="")
    {
        lock(gate)
        {
            var now=clock.GetUtcNow();
            sessions.RemoveAll(s=>s.Until<=now);
            if(sessions.Count>=64 || (role==AdmissionRoles.Candidate && sessions.Count(s=>s.Role==AdmissionRoles.Candidate)>=48))return null;
            string sid=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            sessions.Add(new(sid,name,role,own,now+SessionDuration,intake,grantVersion,device));
            return new(new ClaimsIdentity(new[] {new Claim(ClaimTypes.NameIdentifier,name),new Claim(ClaimTypes.Name,name),new Claim(ClaimTypes.Role,role),new Claim(AdmissionRoles.SessionClaim,sid)},"DemoCookie"));
        }
    }
    private long? AllowedVersion(int intake,string name)
    {
        try{return permissions?.PermissionVersion(intake,name);}
        catch(Exception){return null;}
    }
    private Session? ActiveSession(ClaimsPrincipal user)
    {
        if(user.Identity?.IsAuthenticated!=true)return null;
        string? sid=user.FindFirstValue(AdmissionRoles.SessionClaim), name=user.FindFirstValue(ClaimTypes.NameIdentifier);
        if(sid is null || name is null)return null;
        Session? session;
        lock(gate)
        {
            var now=clock.GetUtcNow();
            sessions.RemoveAll(s=>s.Until<=now);
            session=sessions.Find(s=>s.Id==sid && s.Name==name && user.IsInRole(s.Role));
        }
        // Do not hold the process-wide session lock during I/O. An old cookie cannot
        // become valid again if permission is revoked and granted again between polls.
        if(session?.Role==AdmissionRoles.Staff && permissions is not null &&
           AllowedVersion(session.Intake,session.Name)!=session.GrantVersion)return null;
        return session;
    }
    public int IntakeId(ClaimsPrincipal user)=>ActiveSession(user)?.Intake??throw new UnauthorizedAccessException("Phiên đã hết hạn.");
    public void RequireIntake(ClaimsPrincipal user,int id)
    {
        if(IntakeId(user)!=id)throw new UnauthorizedAccessException("Phiên không thuộc đợt tuyển sinh này.");
    }
    public bool IsActive(ClaimsPrincipal user)=>ActiveSession(user) is not null;
    internal void ForgetStaffSessions(string name,int intake)
    {
        lock(gate)sessions.RemoveAll(s=>s.Role==AdmissionRoles.Staff && s.Name==name && s.Intake==intake);
    }
    /// <summary>Confirm the active officer's own password before issuing a form OTP.</summary>
    public bool VerifyPassword(ClaimsPrincipal user,string password)
    {
        var session=ActiveSession(user);
        if(session is null || session.Role is not (AdmissionRoles.Staff or AdmissionRoles.Admin) ||
           password.Length is 0 or >128)return false;
        if(PersonalOnly || OfficerName(session.Name))
        {
            var profile=permissions?.PersonalLoginFor(session.Name);
            return profile is not null && passwords.VerifyHashedPassword(session.Name,profile.Hash,password)
                !=Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed;
        }
        var account=accounts.Find(a=>a.Name==session.Name);
        if(account is null)return false;
        var actual=Derive(password,account.Salt);
        try{return CryptographicOperations.FixedTimeEquals(actual,account.Hash);}
        finally{CryptographicOperations.ZeroMemory(actual);}
    }
    public void Revoke(ClaimsPrincipal user)
    {
        string? sid=user.FindFirstValue(AdmissionRoles.SessionClaim);
        lock(gate) sessions.RemoveAll(s=>s.Id==sid);
    }
    public bool IsAdmin(ClaimsPrincipal user)=>ActiveSession(user)?.Role==AdmissionRoles.Admin;
    public void RequireStaff(ClaimsPrincipal user)
    {
        if(ActiveSession(user)?.Role is not (AdmissionRoles.Staff or AdmissionRoles.Admin))throw new UnauthorizedAccessException("Phiên cán bộ không hợp lệ. Hãy đăng nhập lại.");
    }
    public void RequireAdmin(ClaimsPrincipal user)
    {
        if(!IsAdmin(user))throw new UnauthorizedAccessException("Chỉ quản trị viên được thực hiện thao tác này.");
    }
    public CandidateIdentity RequireCandidate(ClaimsPrincipal user)
        => ActiveSession(user)?.Candidate ?? throw new UnauthorizedAccessException("Phiên hồ sơ không hợp lệ. Hãy tra cứu bằng mã bí mật.");
    public void RequireDocument(ClaimsPrincipal user,string id,bool staffOnly=false)
    {
        var a=ActiveSession(user);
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
