using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Net;

namespace TuyenSinh.Web.Services;

public static class AuthPages
{
    private static string Token(HttpContext context,IAntiforgery csrf)
    {
        var t=csrf.GetAndStoreTokens(context);
        return $"<input type=\"hidden\" name=\"{WebUtility.HtmlEncode(t.FormFieldName)}\" value=\"{WebUtility.HtmlEncode(t.RequestToken)}\">";
    }
    private static IResult Page(HttpContext context,string title,string body,int status=200)
    {
        context.Response.Headers["Cache-Control"]="no-store";
        return Results.Content("<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><link rel=\"stylesheet\" href=\"/app.css\"><link rel=\"stylesheet\" href=\"/theme-v40.css\"><link rel=\"stylesheet\" href=\"/theme-v43.css\"><link rel=\"stylesheet\" href=\"/theme-v50.css\"><link rel=\"stylesheet\" href=\"/theme-dark.css\"><script>(function(){var t=\"light\";try{if(localStorage.getItem(\"ts-theme\")===\"dark\")t=\"dark\"}catch(e){}document.documentElement.setAttribute(\"data-theme\",t)})()</script><meta name=\"theme-color\" content=\"#0b2350\"><title>"+title+" | Tuyển sinh mô phỏng</title></head><body><main class=\"auth-shell\"><div class=\"auth-brand\"><span class=\"mark\">TS</span><span>HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH<br><small>Mô phỏng học tập · V4.3</small></span></div><div class=\"auth-layout\"><aside class=\"auth-intro\"><p class=\"eyebrow\">Cổng tuyển sinh mô phỏng</p><h2>Quản lý hồ sơ dự tuyển</h2><p>Đăng ký dự tuyển, thẩm định chứng từ và quản lý tiến độ hồ sơ trong cùng một hệ thống học tập.</p><div class=\"auth-feature\"><strong>01</strong> Phiếu dự tuyển &amp; OTP mẫu</div><div class=\"auth-feature\"><strong>02</strong> Học bạ &amp; đối chiếu OCR</div><div class=\"auth-feature\"><strong>03</strong> Thống kê &amp; CTDL&amp;GT</div></aside><section class=\"panel auth-card\"><h1>"+title+"</h1>"+body+"</section></div><p class=\"muted\">Chỉ dùng dữ liệu giả lập trên máy cục bộ. Không phải cổng tuyển sinh chính thức.</p></main><button type=\"button\" class=\"theme-toggle\" aria-pressed=\"false\" title=\"Chuyển sang giao diện tối\"><svg class=\"icon-moon\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><path d=\"M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z\"/></svg><svg class=\"icon-sun\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><circle cx=\"12\" cy=\"12\" r=\"4\"/><path d=\"M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4\"/></svg><span class=\"theme-label\">Giao diện tối</span></button><script src=\"/theme-toggle.js\"></script></body></html>","text/html; charset=utf-8",statusCode:status);
    }
    public static IResult Login(HttpContext c,IAntiforgery csrf)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/");
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"notice\" role=\"alert\">Không đăng nhập được. Kiểm tra tài khoản hoặc thử lại sau.</p>":"";
        return Page(c,"Đăng nhập",error+"<p>Đăng nhập bằng tài khoản mô phỏng được cấp theo vai trò.</p><form class=\"fields\" method=\"post\" action=\"/login\">"+Token(c,csrf)+"<label>Tài khoản<input name=\"username\" autocomplete=\"username\" required maxlength=\"64\"></label><label>Mật khẩu<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\"></label><button type=\"submit\">Đăng nhập</button></form><p class=\"muted\">Danh sách tài khoản thử nghiệm có trong README của dự án.</p>");
    }
    public static async Task<IResult> SignIn(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        if(!c.Request.HasFormContentType)return Results.BadRequest();
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Phiên biểu mẫu không hợp lệ. Mở lại /login.");}
        var form=await c.Request.ReadFormAsync();
        var principal=accounts.SignIn(form["username"].ToString(),form["password"].ToString());
        if(principal is null)return Results.Redirect("/login?error=1");
        accounts.Revoke(c.User);
        await c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,principal,new AuthenticationProperties{IsPersistent=false,AllowRefresh=false,ExpiresUtc=DateTimeOffset.UtcNow+DemoAccounts.SessionDuration});
        return Results.Redirect(principal.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/");
    }
    public static IResult Logout(HttpContext c,IAntiforgery csrf)=>Page(c,"Đăng xuất","<p>Kết thúc phiên đăng nhập hiện tại.</p><form method=\"post\" action=\"/logout\">"+Token(c,csrf)+"<button type=\"submit\">Xác nhận đăng xuất</button> <a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/")+"\">Hủy</a></form>");
    public static async Task<IResult> SignOut(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");}
        accounts.Revoke(c.User);await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/login");
    }
    public static IResult Denied(HttpContext c)=>Page(c,"Không có quyền truy cập","<p role=\"alert\">Vai trò hiện tại không có quyền mở khu vực này.</p><p><a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/")+"\">Về khu vực của bạn</a> · <a href=\"/logout\">Đổi tài khoản</a></p>",403);
}
