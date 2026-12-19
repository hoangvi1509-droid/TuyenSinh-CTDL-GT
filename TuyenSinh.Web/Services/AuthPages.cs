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
        return Results.Content("<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><link rel=\"stylesheet\" href=\"/app.css\"><link rel=\"stylesheet\" href=\"/theme-v40.css\"><link rel=\"stylesheet\" href=\"/theme-v43.css\"><link rel=\"stylesheet\" href=\"/theme-v50.css\"><link rel=\"stylesheet\" href=\"/theme-dark.css\"><script>(function(){var t=\"light\";try{if(localStorage.getItem(\"ts-theme\")===\"dark\")t=\"dark\"}catch(e){}document.documentElement.setAttribute(\"data-theme\",t)})()</script><meta name=\"theme-color\" content=\"#0b2350\"><title>"+title+" | Tuyển sinh mô phỏng</title></head><body><main class=\"auth-shell\"><div class=\"auth-brand\"><span class=\"mark\">TS</span><span>HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH<br><small>Bản mô phỏng học tập</small></span></div><div class=\"auth-layout\"><aside class=\"auth-intro\"><p class=\"eyebrow\">Cổng tuyển sinh mô phỏng</p><h2>Quản lý hồ sơ dự tuyển</h2><p>Nộp phiếu đăng ký, kiểm tra giấy tờ và theo dõi tiến độ hồ sơ ở cùng một nơi.</p><div class=\"auth-feature\">Nộp phiếu và xác nhận bằng mã OTP</div><div class=\"auth-feature\">Đọc học bạ và so với phiếu đăng ký</div><div class=\"auth-feature\">Thống kê hồ sơ và học thuật toán</div></aside><section class=\"panel auth-card\"><h1>"+title+"</h1>"+body+"</section></div><p class=\"muted\">Bản mô phỏng học tập, chỉ dùng dữ liệu giả. Không phải cổng tuyển sinh chính thức.</p></main><button type=\"button\" class=\"theme-toggle\" aria-pressed=\"false\" title=\"Chuyển sang giao diện tối\"><svg class=\"icon-moon\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><path d=\"M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z\"/></svg><svg class=\"icon-sun\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><circle cx=\"12\" cy=\"12\" r=\"4\"/><path d=\"M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4\"/></svg><span class=\"theme-label\">Giao diện tối</span></button><script src=\"/theme-toggle.js\"></script></body></html>","text/html; charset=utf-8",statusCode:status);
    }
    public static IResult Login(HttpContext c,IAntiforgery csrf)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/");
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"notice\" role=\"alert\">Không đăng nhập được. Kiểm tra lại tên đăng nhập và mật khẩu, hoặc thử lại sau ít phút.</p>":"";
        return Page(c,"Đăng nhập",error+"<p>Dùng tài khoản thử nghiệm dành cho cán bộ hoặc thí sinh.</p><form class=\"fields\" method=\"post\" action=\"/login\">"+Token(c,csrf)+"<label>Tên đăng nhập<input name=\"username\" autocomplete=\"username\" required maxlength=\"64\"></label><label>Mật khẩu<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\"></label><button type=\"submit\">Đăng nhập</button></form><p class=\"auth-switch\">Chưa có tài khoản? <a href=\"/register\">Đăng ký tài khoản thí sinh</a></p><p class=\"muted\">Tài khoản cán bộ do quản trị viên cấp. Tài khoản thử nghiệm có sẵn được liệt kê trong tệp README của dự án.</p>");
    }
    public static async Task<IResult> SignIn(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        if(!c.Request.HasFormContentType)return Results.BadRequest();
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Trang đăng nhập đã hết hạn. Hãy mở lại trang đăng nhập.");}
        var form=await c.Request.ReadFormAsync();
        var principal=accounts.SignIn(form["username"].ToString(),form["password"].ToString());
        if(principal is null)return Results.Redirect("/login?error=1");
        accounts.Revoke(c.User);
        await c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,principal,new AuthenticationProperties{IsPersistent=false,AllowRefresh=false,ExpiresUtc=DateTimeOffset.UtcNow+DemoAccounts.SessionDuration});
        return Results.Redirect(principal.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/");
    }
    // ---- Candidate sign-up. Staff accounts are created by an admin inside the app, never here.
    public static IResult Register(HttpContext c,IAntiforgery csrf)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/");
        return RegisterPage(c,csrf,"","","",200);
    }
    private static IResult RegisterPage(HttpContext c,IAntiforgery csrf,string error,string username,string displayName,int status)
    {
        string alert=error.Length>0?"<p class=\"notice\" role=\"alert\">"+WebUtility.HtmlEncode(error)+"</p>":"";
        return Page(c,"Đăng ký tài khoản thí sinh",alert+"<p>Tạo tài khoản để nộp phiếu đăng ký và theo dõi hồ sơ của bạn. Chỉ nhập thông tin giả.</p>"
            +"<form class=\"fields\" method=\"post\" action=\"/register\">"+Token(c,csrf)
            +"<label>Họ tên<input name=\"display_name\" autocomplete=\"name\" required minlength=\"2\" maxlength=\"100\" value=\""+WebUtility.HtmlEncode(displayName)+"\"></label>"
            +"<label>Tên đăng nhập<input name=\"username\" autocomplete=\"username\" required minlength=\"3\" maxlength=\"32\" pattern=\"[a-zA-Z0-9][a-zA-Z0-9._\\-]{2,31}\" aria-describedby=\"username-hint\" value=\""+WebUtility.HtmlEncode(username)+"\"></label>"
            +"<p id=\"username-hint\" class=\"muted\">3–32 ký tự: chữ không dấu, số và các dấu . _ -</p>"
            +"<label>Mật khẩu<input type=\"password\" name=\"password\" autocomplete=\"new-password\" required minlength=\"8\" maxlength=\"128\" aria-describedby=\"password-hint\"></label>"
            +"<p id=\"password-hint\" class=\"muted\">Ít nhất 8 ký tự, có cả chữ và số.</p>"
            +"<label>Nhập lại mật khẩu<input type=\"password\" name=\"confirm\" autocomplete=\"new-password\" required minlength=\"8\" maxlength=\"128\"></label>"
            +"<label class=\"check\"><input type=\"checkbox\" name=\"agree\" value=\"yes\" required> Tôi hiểu đây là bản mô phỏng học tập và chỉ nhập thông tin giả.</label>"
            +"<button type=\"submit\">Tạo tài khoản</button></form>"
            +"<p class=\"auth-switch\">Đã có tài khoản? <a href=\"/login\">Đăng nhập</a></p><p class=\"muted\">Cán bộ tuyển sinh không tự đăng ký; quản trị viên sẽ cấp tài khoản.</p>",status);
    }
    public static async Task<IResult> SignUp(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        if(!c.Request.HasFormContentType)return Results.BadRequest();
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Trang đăng ký đã hết hạn. Hãy mở lại trang đăng ký.");}
        var form=await c.Request.ReadFormAsync();
        string username=form["username"].ToString(),displayName=form["display_name"].ToString(),password=form["password"].ToString(),confirm=form["confirm"].ToString();
        if(username.Length>64||displayName.Length>200||password.Length>128||confirm.Length>128)return RegisterPage(c,csrf,"Thông tin quá dài.","","",400);
        if(form["agree"].ToString()!="yes")return RegisterPage(c,csrf,"Hãy đánh dấu ô xác nhận chỉ dùng thông tin giả.",username,displayName,400);
        try{accounts.RegisterCandidate(username,displayName,password,confirm);}
        catch(Exception e) when(e is ArgumentException or InvalidOperationException){return RegisterPage(c,csrf,e.Message,username,displayName,400);}
        var principal=accounts.SignIn(username,password);
        if(principal is null)return Results.Redirect("/login");
        accounts.Revoke(c.User);
        await c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,principal,new AuthenticationProperties{IsPersistent=false,AllowRefresh=false,ExpiresUtc=DateTimeOffset.UtcNow+DemoAccounts.SessionDuration});
        return Results.Redirect("/candidate");
    }
    public static IResult Logout(HttpContext c,IAntiforgery csrf)=>Page(c,"Đăng xuất","<p>Bạn có chắc muốn đăng xuất?</p><form method=\"post\" action=\"/logout\">"+Token(c,csrf)+"<button type=\"submit\">Đăng xuất</button> <a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/")+"\">Hủy</a></form>");
    public static async Task<IResult> SignOut(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Trang đã hết hạn. Hãy thử lại.");}
        accounts.Revoke(c.User);await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/login");
    }
    public static IResult Denied(HttpContext c)=>Page(c,"Không có quyền truy cập","<p role=\"alert\">Tài khoản của bạn không được mở trang này.</p><p><a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/")+"\">Về trang của bạn</a> · <a href=\"/logout\">Đổi tài khoản</a></p>",403);
}
