using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OtpNet;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TuyenSinh.Web.Services;

public sealed record OfficerSetup(string Name,string Secret,string Ticket);
public sealed record OfficerSession(Guid Reference,string Name,int Intake,DateTimeOffset Until);
internal sealed record PersonalLogin(string Hash,string ProtectedKey);

public sealed partial class DemoAccounts
{
    private sealed record Enrollment(string Name,string InviteHash,string Key,long Until);
    private readonly IDataProtector? seedProtector,ticketProtector;
    private readonly PasswordHasher<string> passwords=new(Options.Create(new PasswordHasherOptions{IterationCount=210_000}));
    public bool PersonalOnly {get;}
    private static string Digest(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string LoginName(string raw)=>raw.Trim().ToLowerInvariant();
    internal static bool OfficerName(string name)=>Regex.IsMatch(name,@"\A[a-z][a-z0-9._]{3,31}\z") && name is not ("admin" or "canbo" or "canbo2");

    public DemoAccounts(TimeProvider clock,SqliteWorkspaceStore store,IDataProtectionProvider keys,string? adminInvite=null)
        :this(clock,store)
    {
        seedProtector=keys.CreateProtector("Admissions.Officer.Seed.v1");
        ticketProtector=keys.CreateProtector("Admissions.Officer.Enrollment.v1");
        if(!string.IsNullOrEmpty(adminInvite))
        {
            if(adminInvite.Length is <32 or >128 || adminInvite.Trim()!=adminInvite)
                throw new InvalidOperationException("Mã khởi tạo quản trị cần 32–128 ký tự, không có khoảng trắng ở hai đầu.");
            store.Invite("admin",Digest(adminInvite),0,clock.GetUtcNow().AddMinutes(15),"system",true);
        }
        PersonalOnly=store.HasPersonalAdmin();
    }

    internal void CheckPilotAdministrator()
    {
        if(!PersonalOnly || permissions?.PersonalLoginFor("admin") is not { } row || seedProtector is null)
            throw new InvalidOperationException("Kích hoạt quản trị cá nhân và xác thực điện thoại trên máy chủ trước khi bật thử nội bộ.");
        try{_ = seedProtector.CreateProtector("admin").Unprotect(row.ProtectedKey);}
        catch(CryptographicException){throw new InvalidOperationException("Không đọc được khóa quản trị. Kiểm tra lại tài khoản chạy dịch vụ và kho khóa.");}
    }

    public string InviteOfficer(ClaimsPrincipal actor,string raw,int intake)
    {
        RequireAdmin(actor);
        string name=LoginName(raw);
        if(!OfficerName(name))throw new ArgumentException("Dùng 4–32 ký tự a–z, chữ số, dấu chấm hoặc gạch dưới. Bắt đầu bằng chữ và tránh tên mẫu.");
        string code=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        permissions!.Invite(name,Digest(code),intake,clock.GetUtcNow().AddMinutes(15),actor.Identity!.Name!);
        return code;
    }

    public OfficerSetup? BeginEnrollment(string raw,string invite)
    {
        string name=LoginName(raw);
        if(ticketProtector is null || invite.Length is <32 or >128 || (!OfficerName(name)&&name!="admin"))return null;
        var now=clock.GetUtcNow();
        string hash=Digest(invite);
        if(!permissions!.ValidInvitation(name,hash,now))return null;
        string secret=Base32Encoding.ToString(RandomNumberGenerator.GetBytes(20));
        var e=new Enrollment(name,hash,secret,now.AddMinutes(5).ToUnixTimeSeconds());
        return new(name,secret,ticketProtector.Protect(JsonSerializer.Serialize(e)));
    }

    public bool FinishEnrollment(string ticket,string password,string code)
    {
        if(ticketProtector is null || ticket.Length is <20 or >2048 || password.Length is <12 or >128 || string.IsNullOrWhiteSpace(password))return false;
        Enrollment? e;
        try{e=JsonSerializer.Deserialize<Enrollment>(ticketProtector.Unprotect(ticket));}
        catch(CryptographicException){return false;}
        var now=clock.GetUtcNow();
        if(e is null || e.Until<=now.ToUnixTimeSeconds() || !Verify(e.Key,code,now,out long step))return false;
        string hash=passwords.HashPassword(e.Name,password);
        return permissions!.ActivateOfficer(e.Name,e.InviteHash,hash,seedProtector!.CreateProtector(e.Name).Protect(e.Key),step,clock.GetUtcNow());
    }

    private static bool Verify(string secret,string code,DateTimeOffset now,out long step)
    {
        step=-1;
        return code.Length==6 && code.All(char.IsAsciiDigit) &&
            new Totp(Base32Encoding.ToBytes(secret)).VerifyTotp(now.UtcDateTime,code,out step,new VerificationWindow(previous:1,future:0));
    }

    private bool VerifyPersonalPassword(string name,string password)
        => permissions?.PersonalLoginFor(name) is { } row &&
           passwords.VerifyHashedPassword(name,row.Hash,password)!=PasswordVerificationResult.Failed;

    private ClaimsPrincipal? PersonalSignIn(string name,string password,int intake,string otp)
    {
        if(permissions is null || seedProtector is null || (!OfficerName(name) && name!="admin"))return null;
        var row=permissions.PersonalLoginFor(name);
        if(row is null){CryptographicOperations.ZeroMemory(Derive(password,accounts[0].Salt));return null;}
        if(passwords.VerifyHashedPassword(name,row.Hash,password)==PasswordVerificationResult.Failed)return null;
        string key;
        try{key=seedProtector.CreateProtector(name).Unprotect(row.ProtectedKey);}
        catch(CryptographicException){return null;}
        if(!Verify(key,otp,clock.GetUtcNow(),out long step))return null;
        long? grant=name=="admin"?0:AllowedVersion(intake,name);
        if(grant is null || !permissions.ConsumeTimeStep(name,step))return null;
        return CreateSession(name,name=="admin"?AdmissionRoles.Admin:AdmissionRoles.Staff,null,intake,grant.Value);
    }

    public List<OfficerSession> StaffSessions(ClaimsPrincipal actor,int intake)
    {
        RequireAdmin(actor);
        lock(gate)
        {
            sessions.RemoveAll(s=>s.Until<=clock.GetUtcNow());
            return sessions.Where(s=>s.Role==AdmissionRoles.Staff && s.Intake==intake)
                .Select(s=>new OfficerSession(s.Reference,s.Name,s.Intake,s.Until)).ToList();
        }
    }
    public void EndStaffSession(ClaimsPrincipal actor,OfficerSession shown)
    {
        RequireAdmin(actor);
        Session? target;
        lock(gate)
        {
            target=sessions.Find(s=>s.Reference==shown.Reference && s.Intake==shown.Intake && s.Name==shown.Name && s.Role==AdmissionRoles.Staff);
            if(target is null)return;
            sessions.Remove(target);
        }
        permissions!.ForIntake(target.Intake).CloseOfficerSession(target.Name,target.Id,actor.Identity!.Name!);
    }
}
