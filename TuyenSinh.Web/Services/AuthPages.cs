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
    /// <summary>Line drawing of an academy building with the flag, drawn for this page (not a copy of any real photo).
    /// Sits behind the left panel's text; purely decorative.</summary>
    private const string CampusArt="<svg class=\"auth-campus\" viewBox=\"0 0 640 220\" aria-hidden=\"true\" focusable=\"false\" preserveAspectRatio=\"xMidYMax meet\">"
        +"<g fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.4\" stroke-linejoin=\"round\">"
        // ground, steps
        +"<path d=\"M0 214H640\"/><path d=\"M150 214v-8h340v8M162 206v-7h316v7\"/>"
        // side wings with window grid
        +"<path d=\"M40 199V128h150v71M450 199V128h150v71M30 128h170M440 128h170\"/>"
        +"<path d=\"M58 144h18v14H58zM92 144h18v14H92zM126 144h18v14h-18zM160 144h18v14h-18zM58 172h18v14H58zM92 172h18v14H92zM126 172h18v14h-18zM160 172h18v14h-18z\"/>"
        +"<path d=\"M462 144h18v14h-18zM496 144h18v14h-18zM530 144h18v14h-18zM564 144h18v14h-18zM462 172h18v14h-18zM496 172h18v14h-18zM530 172h18v14h-18zM564 172h18v14h-18z\"/>"
        // central hall: pediment, entablature, columns, door
        +"<path d=\"M190 199V112h260v87\"/><path d=\"M178 112h284M184 104h272M196 104l124-44 124 44\"/><circle cx=\"320\" cy=\"88\" r=\"9\"/>"
        +"<path d=\"M214 118v81M238 118v81M262 118v81M378 118v81M402 118v81M426 118v81\"/><path d=\"M298 199v-46a22 22 0 0 1 44 0v46\"/>"
        // flagpole
        +"<path d=\"M320 60V8\"/></g>"
        +"<path class=\"auth-campus__flag\" d=\"M320 9h38v24h-38z\"/><path class=\"auth-campus__star\" d=\"m339 14 1.9 4.6 4.9.3-3.8 3.1 1.2 4.8-4.2-2.7-4.2 2.7 1.2-4.8-3.8-3.1 4.9-.3z\"/>"
        +"</svg>";
    /// <summary>An optional real photo of the academy: wwwroot/Picture/Anh_truong.jpg (or hoc-vien.jpg/.jpeg/.png/.webp), blended into the page background. Without one, the line drawing is shown.</summary>
    private static string? CampusPhoto(HttpContext context)
    {
        var env=context.RequestServices.GetService<IWebHostEnvironment>();
        if(env?.WebRootPath is not string root)return null;
        foreach(var name in new[]{"Anh_truong.jpg","hoc-vien.jpg","hoc-vien.jpeg","hoc-vien.png","hoc-vien.webp"})
            if(File.Exists(Path.Combine(root,"Picture",name)))return "/Picture/"+name;
        return null;
    }
    /// <summary>Eye button inside a password box. Hidden until /password-toggle.js runs, so it never shows as a dead button.</summary>
    private const string PasswordToggle="<button type=\"button\" class=\"pw-toggle\" aria-label=\"Hiện mật khẩu\" aria-pressed=\"false\" title=\"Hiện mật khẩu\" hidden>"
        +"<svg class=\"pw-eye\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\" focusable=\"false\"><path d=\"M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/></svg>"
        +"<svg class=\"pw-eye-off\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\" focusable=\"false\"><path d=\"M10.6 5.1A10.4 10.4 0 0 1 12 5c6.4 0 10 7 10 7a17.6 17.6 0 0 1-2.9 3.9M6.6 6.6C3.8 8.4 2 12 2 12s3.6 7 10 7a9.7 9.7 0 0 0 5.4-1.6\"/><path d=\"M9.9 9.9a3 3 0 0 0 4.2 4.2\"/><path d=\"m3 3 18 18\"/></svg>"
        +"</button>";
    private static IResult Page(HttpContext context,string title,string body,int status=200,bool wide=false)
    {
        context.Response.Headers["Cache-Control"]="no-store";
        string? photo=CampusPhoto(context);
        // Sign-in card: academy intro on the left, the form on the right, centred in the window.
        string html="<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><link rel=\"preconnect\" href=\"https://fonts.googleapis.com\"><link rel=\"preconnect\" href=\"https://fonts.gstatic.com\" crossorigin><link rel=\"stylesheet\" href=\"https://fonts.googleapis.com/css2?family=Be+Vietnam+Pro:wght@400;500;600;700&family=JetBrains+Mono:wght@400;500;600&display=swap\"><link rel=\"stylesheet\" href=\"/site.css?v=25\"><script>(function(){var t=matchMedia(\"(prefers-color-scheme: dark)\").matches?\"dark\":\"light\";try{var o=localStorage.getItem(\"ts-theme-override\");if(o===\"dark\"||o===\"light\")t=o}catch(e){}document.documentElement.setAttribute(\"data-theme\",t)})()</script><meta name=\"theme-color\" content=\"#0a2f86\"><title>"+title+" | Tuyển sinh mô phỏng</title></head><body class=\"auth-body\">"
            +"<main class=\"auth-shell\" id=\"main-content\">"
            +"<div class=\"auth-layout"+(photo is null?"":" auth-layout--photo")+"\""+(photo is null?"":" style=\"--campus:url('"+photo+"')\"")+"><aside class=\"auth-intro\">"
            +"<div class=\"auth-lockup\"><div class=\"auth-emblem\"><img src=\"/Picture/Logo_Aca.png\" alt=\"Logo Học viện Kỹ thuật và Công nghệ An ninh\" width=\"132\" height=\"132\"></div>"
            +"<div class=\"auth-lockup__text\"><strong>Học viện Kỹ thuật và Công nghệ An ninh</strong><small>Hệ thống tuyển sinh · bản mô phỏng học tập</small></div></div>"
            +"<div class=\"auth-intro__body\"><p class=\"auth-intro__title\">Quản lý hồ sơ dự tuyển</p><p>Nộp phiếu đăng ký, kiểm tra giấy tờ và theo dõi tiến độ hồ sơ ở cùng một nơi.</p>"
            +"<ul class=\"auth-features\"><li>"+Ui.Chip("key","amber")+"<span>Nộp phiếu và xác nhận bằng mã OTP</span></li><li>"+Ui.Chip("sparkles","teal")+"<span>Đọc học bạ từ ảnh và so với phiếu đăng ký</span></li><li>"+Ui.Chip("chart","rose")+"<span>Xếp hạng theo điểm xét tuyển và thống kê hồ sơ</span></li></ul></div>"
            +(photo is null?CampusArt:"")+"</aside>"
            +"<div class=\"auth-stage\"><section class=\"auth-card"+(wide?" auth-card--wide":"")+"\"><div class=\"auth-card__badge\" aria-hidden=\"true\">"+Ui.IconSvg("shield")+"</div><h1>"+title+"</h1>"+body+"</section></div></div>"
            +"<p class=\"auth-note\">Bản mô phỏng học tập, chỉ dùng dữ liệu giả. Không phải cổng tuyển sinh chính thức.</p></main>"
            +Ui.ThemeToggleHtml("theme-toggle--float")+"<script src=\"/theme-toggle.js\"></script><script src=\"/password-toggle.js?v=1\"></script></body></html>";
        return Results.Content(html,"text/html; charset=utf-8",statusCode:status);
    }
    public static IResult Login(HttpContext c,IAntiforgery csrf)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate":"/");
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"portal-alert\" role=\"alert\">Không đăng nhập được. Kiểm tra lại tên đăng nhập và mật khẩu, hoặc thử lại sau ít phút.</p>":"";
        return Page(c,"Đăng nhập",error+"<p>Dành cho thí sinh và cán bộ tuyển sinh.</p><form class=\"fields\" method=\"post\" action=\"/login\">"+Token(c,csrf)+"<label>Tên đăng nhập<span class=\"input-icon\">"+Ui.IconSvg("user")+"<input name=\"username\" autocomplete=\"username\" autocapitalize=\"none\" spellcheck=\"false\" required maxlength=\"64\" placeholder=\"Nhập tên đăng nhập\"></span></label><label>Mật khẩu<span class=\"input-icon pw-field\">"+Ui.IconSvg("key")+"<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\" placeholder=\"Nhập mật khẩu\">"+PasswordToggle+"</span></label><button type=\"submit\">Đăng nhập</button></form><p class=\"auth-switch\">Chưa có tài khoản? <a href=\"/register\">Đăng ký tài khoản thí sinh</a></p><p class=\"muted\">Tài khoản cán bộ do quản trị viên cấp. Tài khoản mẫu có trong tệp README.</p>");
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
            +"<label>Mật khẩu<span class=\"pw-field\"><input type=\"password\" name=\"password\" autocomplete=\"new-password\" required minlength=\"8\" maxlength=\"128\" aria-describedby=\"password-hint\">"+PasswordToggle+"</span><small id=\"password-hint\" class=\"field-hint\">Ít nhất 8 ký tự, có cả chữ và số.</small></label>"
            +"<label>Nhập lại mật khẩu<span class=\"pw-field\"><input type=\"password\" name=\"confirm\" autocomplete=\"new-password\" required minlength=\"8\" maxlength=\"128\">"+PasswordToggle+"</span></label>"
            +"<label class=\"check\"><input type=\"checkbox\" name=\"agree\" value=\"yes\" required> Tôi hiểu đây là bản mô phỏng học tập và chỉ nhập thông tin giả.</label>"
            +"<button type=\"submit\">Tạo tài khoản</button></form>"
            +"<p class=\"auth-switch\">Đã có tài khoản? <a href=\"/login\">Đăng nhập</a></p><p class=\"muted\">Tài khoản cán bộ do quản trị viên cấp.</p>",status,wide:true);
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
