using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Net;
using TuyenSinh.Web.Components;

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
        // Sign-in card: academy intro on the left, the form on the right, centred in the window.
        string html="<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><link rel=\"preconnect\" href=\"https://fonts.googleapis.com\"><link rel=\"preconnect\" href=\"https://fonts.gstatic.com\" crossorigin><link rel=\"stylesheet\" href=\"https://fonts.googleapis.com/css2?family=Be+Vietnam+Pro:wght@400;500;600;700;800&display=swap\"><link rel=\"stylesheet\" href=\"/site.css?v=10\"><script>(function(){var t=\"light\";try{if(localStorage.getItem(\"ts-theme\")===\"dark\")t=\"dark\"}catch(e){}document.documentElement.setAttribute(\"data-theme\",t)})()</script><meta name=\"theme-color\" content=\"#0b1f3a\"><title>"+title+" | Tuyển sinh mô phỏng</title></head><body class=\"auth-body\">"
            +"<main class=\"auth-shell\" id=\"main-content\">"
            +"<div class=\"auth-layout\"><aside class=\"auth-intro\"><div class=\"auth-brand\"><img src=\"/Picture/Logo_Aca.png\" alt=\"\" width=\"48\" height=\"48\"><span>Học viện Kỹ thuật và Công nghệ An ninh<small>Hệ thống tuyển sinh · bản mô phỏng</small></span></div>"
            +"<div class=\"auth-intro__body\"><p class=\"auth-intro__title\">Quản lý hồ sơ dự tuyển</p><p>Nộp phiếu đăng ký, kiểm tra giấy tờ và theo dõi tiến độ hồ sơ ở cùng một nơi.</p>"
            +Ui.HeroArtHtml
            +"<ul class=\"auth-features\"><li>"+Ui.Chip("key","amber")+"<span>Nộp phiếu và xác nhận bằng mã OTP</span></li><li>"+Ui.Chip("sparkles","teal")+"<span>Đọc học bạ từ ảnh và so với phiếu đăng ký</span></li><li>"+Ui.Chip("chart","rose")+"<span>Thống kê hồ sơ và học thuật toán</span></li></ul></div></aside>"
            +"<section class=\"auth-card\"><h1>"+title+"</h1>"+body+"</section></div>"
            +"<p class=\"auth-note\">Bản mô phỏng học tập, chỉ dùng dữ liệu giả. Không phải cổng tuyển sinh chính thức.</p></main>"
            +Ui.ThemeToggleHtml("theme-toggle--float")+"<script src=\"/theme-toggle.js\"></script></body></html>";
        return Results.Content(html,"text/html; charset=utf-8",statusCode:status);
    }
    public static IResult Login(HttpContext c,IAntiforgery csrf)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/");
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"portal-alert\" role=\"alert\">Không đăng nhập được. Kiểm tra lại tên đăng nhập và mật khẩu, hoặc thử lại sau ít phút.</p>":"";
        return Page(c,"Đăng nhập",error+"<p>Dành cho thí sinh và cán bộ tuyển sinh.</p><form class=\"fields\" method=\"post\" action=\"/login\">"+Token(c,csrf)+"<label>Tên đăng nhập<input name=\"username\" autocomplete=\"username\" autocapitalize=\"none\" spellcheck=\"false\" required maxlength=\"64\"></label><label>Mật khẩu<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\"></label><button type=\"submit\">Đăng nhập</button></form><p class=\"auth-switch\">Chưa có tài khoản? <a href=\"/register\">Đăng ký tài khoản thí sinh</a></p><p class=\"muted\">Tài khoản cán bộ do quản trị viên cấp. Tài khoản mẫu có trong tệp README.</p>");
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
        string alert=error.Length>0?"<p class=\"portal-alert\" role=\"alert\">"+WebUtility.HtmlEncode(error)+"</p>":"";
        return Page(c,"Đăng ký tài khoản thí sinh",alert+"<p>Tạo tài khoản để nộp phiếu và theo dõi hồ sơ. Chỉ nhập thông tin giả.</p>"
            +"<form class=\"fields register-form\" method=\"post\" action=\"/register\">"+Token(c,csrf)
            +"<label>Họ tên<input name=\"display_name\" autocomplete=\"name\" required minlength=\"2\" maxlength=\"100\" value=\""+WebUtility.HtmlEncode(displayName)+"\"></label>"
            +"<label>Tên đăng nhập<input name=\"username\" autocomplete=\"username\" autocapitalize=\"none\" spellcheck=\"false\" required minlength=\"3\" maxlength=\"32\" pattern=\"[a-zA-Z0-9][a-zA-Z0-9._\\-]{2,31}\" aria-describedby=\"username-hint\" value=\""+WebUtility.HtmlEncode(username)+"\"><small id=\"username-hint\" class=\"field-hint\">3–32 ký tự: chữ không dấu, số, dấu . _ -</small></label>"
            +"<label>Mật khẩu<input type=\"password\" name=\"password\" autocomplete=\"new-password\" required minlength=\"8\" maxlength=\"128\" aria-describedby=\"password-hint\"><small id=\"password-hint\" class=\"field-hint\">Ít nhất 8 ký tự, có cả chữ và số.</small></label>"
            +"<label>Nhập lại mật khẩu<input type=\"password\" name=\"confirm\" autocomplete=\"new-password\" required minlength=\"8\" maxlength=\"128\"></label>"
            +"<label class=\"check\"><input type=\"checkbox\" name=\"agree\" value=\"yes\" required> Tôi hiểu đây là bản mô phỏng học tập và chỉ nhập thông tin giả.</label>"
            +"<button type=\"submit\">Tạo tài khoản</button></form>"
            +"<p class=\"auth-switch\">Đã có tài khoản? <a href=\"/login\">Đăng nhập</a></p><p class=\"muted\">Tài khoản cán bộ do quản trị viên cấp.</p>",status);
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
    public static IResult Logout(HttpContext c,IAntiforgery csrf)=>Page(c,"Đăng xuất","<p>Bạn có chắc muốn đăng xuất?</p><form method=\"post\" action=\"/logout\">"+Token(c,csrf)+"<div class=\"actions\"><button type=\"submit\">Đăng xuất</button><a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/")+"\">Hủy</a></div></form>");
    public static async Task<IResult> SignOut(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Trang đã hết hạn. Hãy thử lại.");}
        accounts.Revoke(c.User);await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/login");
    }
    public static IResult Denied(HttpContext c)=>Page(c,"Không có quyền truy cập","<p role=\"alert\">Tài khoản của bạn không được mở trang này.</p><p><a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/")+"\">Về trang của bạn</a> · <a href=\"/logout\">Đổi tài khoản</a></p>",403);
}
