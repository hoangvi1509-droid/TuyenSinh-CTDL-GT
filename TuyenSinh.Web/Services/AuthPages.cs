using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Net;
using System.Security.Claims;
using TuyenSinh.Web.Components;

namespace TuyenSinh.Web.Services;

public static partial class AuthPages
{
    private static string Token(HttpContext context,IAntiforgery csrf)
    {
        var t=csrf.GetAndStoreTokens(context);
        return $"<input type=\"hidden\" name=\"{WebUtility.HtmlEncode(t.FormFieldName)}\" value=\"{WebUtility.HtmlEncode(t.RequestToken)}\">";
    }
    private static IResult Page(HttpContext context,string title,string body,int status=200)
    {
        context.Response.Headers["Cache-Control"]="no-store";
        return Results.Content("<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><link rel=\"stylesheet\" href=\"/app.css\"><link rel=\"stylesheet\" href=\"/theme-v40.css\"><link rel=\"stylesheet\" href=\"/theme-v43.css\"><link rel=\"stylesheet\" href=\"/theme-v44.css\"><link rel=\"stylesheet\" href=\"/theme-v50.css\"><link rel=\"stylesheet\" href=\"/theme-dark.css\"><link rel=\"stylesheet\" href=\"/site.css\"><link rel=\"stylesheet\" href=\"/integration-v91.css\"><script>(function(){var t=\"light\";try{if(localStorage.getItem(\"ts-theme\")===\"dark\")t=\"dark\"}catch(e){}document.documentElement.setAttribute(\"data-theme\",t)})()</script><meta name=\"theme-color\" content=\"#0b2350\"><title>"+title+" | Tuyển sinh mô phỏng</title></head><body class=\"auth-body\"><main class=\"auth-shell\"><div class=\"auth-brand\"><img src=\"/Picture/Logo_Aca.png\" alt=\"\" width=\"44\" height=\"44\"><span>HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH<br><small>Mô phỏng học tập · V9.1.1</small></span></div><div class=\"auth-layout\"><aside class=\"auth-intro\"><p class=\"eyebrow\">Cổng tuyển sinh mô phỏng</p><h2>Quản lý hồ sơ dự tuyển</h2><p>Đăng ký dự tuyển, thẩm định chứng từ và quản lý tiến độ hồ sơ trong cùng một hệ thống học tập.</p><div class=\"auth-feature\"><strong>Thí sinh</strong> · Nộp phiếu và theo dõi tiến độ</div><div class=\"auth-feature\"><strong>Cán bộ</strong> · Tiếp nhận và thẩm định hồ sơ</div><div class=\"auth-feature\"><strong>Học tập</strong> · CTDL&amp;GT và thực nghiệm</div></aside><div class=\"auth-stage\"><section class=\"panel auth-card auth-card--wide\"><h1>"+title+"</h1>"+body+"</section></div></div><p class=\"auth-note-v91\">Chỉ dùng dữ liệu giả lập trên máy cục bộ. Không phải cổng tuyển sinh chính thức.</p></main><button type=\"button\" class=\"theme-toggle theme-toggle--float\" aria-pressed=\"false\" title=\"Chuyển sang giao diện tối\"><svg class=\"icon-moon\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><path d=\"M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z\"/></svg><svg class=\"icon-sun\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" aria-hidden=\"true\"><circle cx=\"12\" cy=\"12\" r=\"4\"/><path d=\"M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4\"/></svg><span class=\"theme-label\">Giao diện tối</span></button><script src=\"/theme-toggle.js\"></script></body></html>","text/html; charset=utf-8",statusCode:status);
    }
    private static string IntakeSelect(IntakeDirectory directory,bool start=false)
    {
        var now=DateTimeOffset.UtcNow;
        var choices=directory.All().Select(x=>$"<option value='{x.Id}' {(start&&!x.Accepts(now)?"disabled":"")}>{WebUtility.HtmlEncode(x.Name)} · {x.State(now)} · {x.Schedule}</option>");
        return "<label>Đợt tuyển sinh<select name='intake' required>"+string.Concat(choices)+"</select></label>";
    }
    public static IResult CandidateLanding(HttpContext c,IAntiforgery csrf,IntakeDirectory directory)
    {
        if(c.User.Identity?.IsAuthenticated==true)
            return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff");
        string token=Token(c,csrf);
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"notice\" role=\"alert\">Không mở được hồ sơ bằng thông tin đã cung cấp. Kiểm tra mã bí mật hoặc thử lại sau.</p>":"";
        if(c.Request.Query.ContainsKey("closed"))error="<p class='notice' role='alert'>Đợt đã ngừng nhận phiếu mới. Hãy chọn đợt đang nhận hoặc tra cứu phiếu đã nộp.</p>";
        return Page(c,"Cổng thí sinh",error+
            "<p>Không cần tài khoản, không cần mật khẩu. Chỉ sử dụng dữ liệu mô phỏng trên máy cục bộ.</p>"+
            "<h2>Đăng ký dự tuyển</h2><form class=\"fields\" method=\"post\" action=\"/candidate/start\">"+token+IntakeSelect(directory,true)+
            "<label>Chọn số điện thoại giả lập<select name=\"phone\" required><option value=\"0900000001\">0900000001</option><option value=\"0900000002\">0900000002</option><option value=\"0900000003\">0900000003</option></select></label>"+
            "<button type=\"submit\">Bắt đầu đăng ký</button></form><hr>"+
            "<h2>Tra cứu hoặc bổ sung hồ sơ</h2><form class=\"fields\" method=\"post\" action=\"/candidate/access\">"+token+IntakeSelect(directory)+
            "<label>Mã tra cứu bí mật<input name=\"receipt\" type=\"password\" autocomplete=\"off\" minlength=\"32\" maxlength=\"32\" required></label><button type=\"submit\" class=\"secondary\">Mở hồ sơ của tôi</button></form>"+
            "<p><a href=\"/huong-dan.html#thi-sinh\">Hướng dẫn thí sinh</a> · <a href=\"/login\">Cán bộ / Quản trị viên</a></p>");
    }
    private static async Task<bool> ValidForm(HttpContext c,IAntiforgery csrf)
    {
        if(!c.Request.HasFormContentType)return false;
        try { await csrf.ValidateRequestAsync(c);return true; } catch(AntiforgeryValidationException){return false;}
    }
    private static Task SetCandidateSession(HttpContext c,ClaimsPrincipal principal)
        => c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,principal,new AuthenticationProperties{IsPersistent=false,AllowRefresh=false,ExpiresUtc=DateTimeOffset.UtcNow+DemoAccounts.SessionDuration});
    public static async Task<IResult> StartCandidate(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var f=await c.Request.ReadFormAsync();
            var store=directory.Resolve(f["intake"].ToString());
            var ticket=store.CreateCandidateAccess(f["phone"].ToString());
            var principal=accounts.OpenCandidateSession(ticket.Identity,store.IntakeId);
            if(principal is not null)await SetCandidateSession(c,principal);
            string next=principal is null?"<p>Hiện chưa mở được phiên. Giữ mã bí mật và tra cứu lại từ trang chủ.</p><a class=\"guide-link\" href=\"/\">Về trang chủ</a>":"<a class=\"guide-link\" href=\"/candidate/ho-so\">Tiếp tục nhập phiếu</a>";
            return Page(c,"Lưu mã tra cứu bí mật","<p>Đợt tuyển sinh · "+WebUtility.HtmlEncode(store.CurrentIntake().Name)+"</p><p>Mã hồ sơ: <strong id=\"applicant-id\">"+WebUtility.HtmlEncode(ticket.Identity.ApplicantId)+"</strong></p>"+
                "<label>Mã tra cứu bí mật<input id=\"receipt-code\" readonly value=\""+WebUtility.HtmlEncode(ticket.AccessCode)+"\"></label>"+
                "<p>Hãy sao chép mã bí mật vào nơi an toàn. Mã chỉ hiển thị ở đây một lần, dùng để mở hồ sơ sau này. Không gửi mã cho người khác. Đây là bản demo; chưa có khôi phục mã đã mất.</p>"+next);
        }
        catch(ArgumentException){return Results.Redirect("/?error=1");}
        catch(IntakeClosedException){return Results.Redirect("/?closed=1");}
        catch(InvalidOperationException){return Results.Redirect("/?error=1");}
        catch(Microsoft.Data.Sqlite.SqliteException){return Results.Redirect("/?error=1");}
    }
    public static async Task<IResult> AccessCandidate(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var form=await c.Request.ReadFormAsync();
            var store=directory.Resolve(form["intake"].ToString());
            var own=store.ResolveCandidateAccess(form["receipt"].ToString());
            if(own is null)return Results.Redirect("/?error=1");
            var principal=accounts.OpenCandidateSession(own,store.IntakeId);
            if(principal is null)return Results.Redirect("/?error=1");
            await SetCandidateSession(c,principal);
            return Results.Redirect("/candidate/ho-so");
        }
        catch(Microsoft.Data.Sqlite.SqliteException){return Results.Redirect("/?error=1");}
        catch(InvalidOperationException){return Results.Redirect("/?error=1");}
    }
    public static IResult Login(HttpContext c,IAntiforgery csrf,IntakeDirectory directory,DemoAccounts accounts)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff");
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"notice\" role=\"alert\">Không đăng nhập được. Kiểm tra tài khoản và quyền vào đợt đã chọn.</p>":"";
        if(c.Request.Query.ContainsKey("ready"))error="<p role='status'>Đã kích hoạt. Đợi mã mới trên điện thoại rồi đăng nhập đúng đợt.</p>";
        string mode=accounts.PersonalOnly?"Đã tắt tài khoản mẫu. Dùng mã xác thực trên điện thoại.":"Đang ở chế độ lớp học. Chỉ các tài khoản mẫu được bỏ trống mã.";
        return StaffLoginPage(c,"Đăng nhập cán bộ",error+"<p>Chỉ cán bộ tuyển sinh và quản trị viên dùng tài khoản.</p>"
            +"<form class=\"fields\" method=\"post\" action=\"/login\">"+Token(c,csrf)+IntakeSelect(directory)
            +"<label>Tài khoản<span class=\"input-icon\">"+Ui.IconSvg("user")+"<input name=\"username\" autocomplete=\"username\" autocapitalize=\"none\" spellcheck=\"false\" required maxlength=\"64\" placeholder=\"Nhập tên đăng nhập\"></span></label>"
            +"<label>Mật khẩu<span class=\"input-icon\">"+Ui.IconSvg("key")+"<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\" placeholder=\"Nhập mật khẩu\"></span></label>"
            +"<label>Mã xác thực 6 số<span class=\"input-icon\">"+Ui.IconSvg("shield")+"<input name='otp' inputmode='numeric' autocomplete='one-time-code' maxlength='6' placeholder='Nhập mã trên điện thoại'></span></label>"
            +"<small class=\"auth-mode\">"+mode+"</small><button type='submit'>Đăng nhập</button></form>"
            +"<p class=\"auth-switch\"><a href='/activate'>Kích hoạt tài khoản được mời</a></p>"
            +"<p class=\"muted\"><a href=\"/huong-dan.html\">Lần đầu sử dụng? Xem hướng dẫn theo vai trò</a> · <a href=\"/\">Về cổng thí sinh (không cần tài khoản)</a></p>");
    }
    public static async Task<IResult> SignIn(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff");
        if(!c.Request.HasFormContentType)return Results.BadRequest();
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Phiên biểu mẫu không hợp lệ. Mở lại /login.");}
        var form=await c.Request.ReadFormAsync();
        int intake;
        try{intake=directory.Resolve(form["intake"].ToString()).IntakeId;}
        catch(InvalidOperationException){return Results.Redirect("/login?error=1");}
        var principal=accounts.SignIn(form["username"].ToString(),form["password"].ToString(),intake,form["otp"].ToString());
        if(principal is null)return Results.Redirect("/login?error=1");
        accounts.Revoke(c.User);
        await c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,principal,new AuthenticationProperties{IsPersistent=false,AllowRefresh=false,ExpiresUtc=DateTimeOffset.UtcNow+DemoAccounts.SessionDuration});
        return Results.Redirect("/staff");
    }
    public static IResult Logout(HttpContext c,IAntiforgery csrf)=>Page(c,"Kết thúc phiên","<p>Kết thúc phiên hiện tại. Nếu là thí sinh, giữ mã tra cứu bí mật để quay lại.</p><form method=\"post\" action=\"/logout\">"+Token(c,csrf)+"<button type=\"submit\">Xác nhận đăng xuất</button> <a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff")+"\">Hủy</a></form>");
    public static async Task<IResult> SignOut(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");}
        bool candidate=c.User.IsInRole(AdmissionRoles.Candidate);accounts.Revoke(c.User);await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect(candidate?"/":"/login");
    }
    public static IResult Denied(HttpContext c)=>Page(c,"Không có quyền truy cập","<p role=\"alert\">Vai trò hiện tại không có quyền mở khu vực này.</p><p><a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff")+"\">Về khu vực của bạn</a> · <a href=\"/logout\">Đổi tài khoản</a></p>",403);
}
