using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using QRCoder;
using TuyenSinh.Core;
using TuyenSinh.Web.Components;
namespace TuyenSinh.Web.Services;

public sealed record PrintKey(int Scope,string Code,int Revision);
public sealed record PrintedForm(Applicant File,string Lookup,string Image);

public static class ApplicationPrinting
{
    public const int Limit=20;
    private const string Purpose="TuyenSinh.Print.Lookup.v1";
    public static string Protect(IDataProtectionProvider keys,PrintKey key)
        =>keys.CreateProtector(Purpose).Protect(JsonSerializer.Serialize(key));
    public static PrintKey? Read(IDataProtectionProvider keys,string? token)
    {
        if(string.IsNullOrEmpty(token)||token.Length>1024)return null;
        try{return JsonSerializer.Deserialize<PrintKey>(keys.CreateProtector(Purpose).Unprotect(token));}
        catch(Exception e) when(e is CryptographicException or FormatException or JsonException){return null;}
    }

    public static Applicant[] Batch(AdmissionWorkspace ws,int start)
    {
        if(start<0||start%Limit!=0)return [];
        return ws.All().Where(a=>a.Registration?.Form2026 is not null && a.Status!=FileStatus.Archived)
            .OrderBy(a=>a.Id,StringComparer.Ordinal).Skip(start).Take(Limit).ToArray();
    }
    public static byte[] Qr(string url)=>PngByteQRCodeHelper.GetQRCode(url,QRCodeGenerator.ECCLevel.Q,6);

    public static IResult Sheet(HttpContext http,DemoAccounts accounts,IntakeDirectory directory,
        IDataProtectionProvider keys,string? ticket,int? start,long? version,int? scope)
    {
        try
        {
            var user=http.User;
            var store=directory.For(user);
            var intake=directory.ById(store.IntakeId);
            Applicant[] files;
            if(start.HasValue)
            {
                accounts.RequireAdmin(user);
                if(ticket is not null||scope!=store.IntakeId||!version.HasValue)return Results.BadRequest();
                var snapshot=store.LoadOrCreate();
                if(version.Value!=snapshot.Version)return Results.Conflict("Dữ liệu đã thay đổi. Cập nhật thống kê rồi in lại.");
                files=Batch(snapshot.Workspace,start.Value);
                if(files.Length==0)return Results.NotFound();
                store.RecordExport(user.Identity!.Name!,"Mở bản in "+files.Length+" phiếu",snapshot.Version,intake.Revision);
            }
            else
            {
                if(Read(keys,ticket) is not { } key)return Results.NotFound();
                var file=store.Printable(user,accounts,key);
                if(file.Revision!=key.Revision)return Results.Conflict("Phiếu đã thay đổi. Mở lại phiếu hiện tại.");
                files=[file];
            }
            string origin=$"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}";
            var forms=files.Select(a=>{
                string link=origin+"/print/lookup?ticket="+Protect(keys,new(store.IntakeId,a.Id,a.Revision));
                return new PrintedForm(a,link,"data:image/png;base64,"+Convert.ToBase64String(Qr(link)));
            }).ToArray();
            return new RazorComponentResult<PrintSheets>(new {Forms=forms,SessionName=intake.Name});
        }
        catch(UnauthorizedAccessException){return Results.StatusCode(403);}
        catch(InvalidOperationException){return Results.Conflict("Không thể mở bản in. Cập nhật hồ sơ rồi thử lại.");}
    }
    public static IResult Lookup(HttpContext http,DemoAccounts accounts,IntakeDirectory directory,
        IDataProtectionProvider keys,string? ticket)
    {
        if(!accounts.IsActive(http.User))
            return Results.Content("""<!doctype html><html lang="vi"><meta charset="utf-8"><title>Tra cứu phiếu</title><h1>Tra cứu phiếu</h1><p>Hãy <a href="/" target="_blank" rel="noopener">tra cứu bằng mã bí mật</a> hoặc <a href="/login" target="_blank" rel="noopener">đăng nhập cán bộ</a>. Sau đó tải lại trang này.</p></html>""","text/html; charset=utf-8");
        if(Read(keys,ticket) is not { } key)return Results.NotFound();
        try
        {
            var a=directory.For(http.User).Printable(http.User,accounts,key);
            var state=a.Revision==key.Revision?"Bản in cùng phiên bản với phiếu đang lưu.":"Bản in đã cũ. Hãy mở lại phiếu hiện tại.";
            return Results.Text($"{state}\nMã hồ sơ {a.Id} · Bản in v{key.Revision} · Hiện tại v{a.Revision} · {Labels.Status(a.Status)}");
        }
        catch(UnauthorizedAccessException){return Results.StatusCode(403);}
        catch(InvalidOperationException){return Results.NotFound();}
    }
}

public sealed partial class SqliteWorkspaceStore
{
    public Applicant Printable(ClaimsPrincipal user,DemoAccounts accounts,PrintKey key)
    {
        accounts.RequireIntake(user,IntakeId);
        if(key.Scope!=IntakeId)throw new UnauthorizedAccessException();
        accounts.RequireDocument(user,key.Code);
        var own=user.IsInRole(AdmissionRoles.Candidate)?accounts.RequireCandidate(user):null;
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        if(own is not null)RequireGrant(c,t,own);
        else RequireGrantForOfficer(c,t,user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var file=ReadWorkspace(c,t).Workspace.Find(key.Code);
        if(file?.Registration?.Form2026 is null || file.Status==FileStatus.Archived)
            throw new InvalidOperationException();
        t.Commit();return file;
    }
}
