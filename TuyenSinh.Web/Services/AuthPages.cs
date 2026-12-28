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
    // All public-facing authentication pages share the teammate's presentation.
    private static IResult Page(HttpContext context,string title,string body,int status=200)
        => ThanhAuthPage(context,title,body,status);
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
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"notice\" role=\"alert\">Không mở được hồ sơ. Kiểm tra mã kích hoạt, số điện thoại, OTP hoặc mã tra cứu rồi thử lại.</p>":"";
        if(c.Request.Query.ContainsKey("closed"))error="<p class='notice' role='alert'>Đợt đã ngừng nhận phiếu mới. Hãy chọn đợt đang nhận hoặc tra cứu phiếu đã nộp.</p>";
        return ThanhAuthPage(c,"Cổng thí sinh",error+
            "<p>Không cần tài khoản, không cần mật khẩu. Chỉ kích hoạt bằng mã riêng do cán bộ cấp theo danh sách đã duyệt.</p>"+
            "<h2>Kích hoạt hồ sơ dự tuyển</h2><form class=\"fields\" method=\"post\" action=\"/candidate/start\">"+token+IntakeSelect(directory,true)+
            "<label>Mã kích hoạt được cấp<input name=\"invite\" type=\"password\" autocomplete=\"off\" minlength=\"32\" maxlength=\"32\" required placeholder=\"Nhập mã 32 ký tự\"></label>"+
            "<label>Chọn số điện thoại giả lập<select name=\"phone\" required><option value=\"0900000001\">0900000001</option><option value=\"0900000002\">0900000002</option><option value=\"0900000003\">0900000003</option></select></label>"+
            "<button type=\"submit\">Bắt đầu đăng ký</button></form><hr>"+
            "<h2>Tra cứu hoặc bổ sung hồ sơ</h2><form class=\"fields\" method=\"post\" action=\"/candidate/access\">"+token+IntakeSelect(directory)+
            "<label>Mã tra cứu bí mật<input name=\"receipt\" type=\"password\" autocomplete=\"off\" minlength=\"32\" maxlength=\"32\" required></label><button type=\"submit\" class=\"secondary\">Mở hồ sơ của tôi</button></form>"+
            "<p class=\"auth-switch\"><a href=\"/huong-dan.html#thi-sinh\">Hướng dẫn thí sinh</a> · <a href=\"/login\">Cán bộ / Quản trị viên</a></p>",candidateLanding:true);
    }
    private static async Task<bool> ValidForm(HttpContext c,IAntiforgery csrf)
    {
        if(!c.Request.HasFormContentType)return false;
        try { await csrf.ValidateRequestAsync(c);return true; } catch(AntiforgeryValidationException){return false;}
    }
    private static Task SetCandidateSession(HttpContext c,ClaimsPrincipal principal)
        => c.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,principal,new AuthenticationProperties{IsPersistent=false,AllowRefresh=false,ExpiresUtc=DateTimeOffset.UtcNow+DemoAccounts.SessionDuration});
    public static async Task<IResult> StartCandidate(HttpContext c,IAntiforgery csrf,IntakeDirectory directory,CandidateStartOtp otp,RegistrationMonitor monitor)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var f=await c.Request.ReadFormAsync();
            var store=directory.Resolve(f["intake"].ToString());
            string phone=f["phone"].ToString();
            var digest=store.TryValidateCandidateInvitation(f["invite"].ToString(),phone);
            if(digest is null)
            {
                monitor.Record(store.IntakeId,RegistrationEvent.InvitationRejected);
                return Results.Redirect("/?error=1");
            }
            var challenge=otp.Issue(store.IntakeId,digest,phone);
            return Page(c,"Xác minh mã kích hoạt","<p>Mã hợp lệ. Xác nhận bước OTP trước khi tạo hồ sơ.</p>"+
                "<p class='notice'>OTP mô phỏng, không gửi SMS thật: <strong id='activation-demo-otp'>"+challenge.Code+"</strong></p>"+
                "<form class='fields' method='post' action='/candidate/confirm-start'>"+Token(c,csrf)+
                "<input type='hidden' name='ticket' value='"+challenge.Ticket+"'>"+
                "<label>Mã OTP kích hoạt<input name='otp' required inputmode='numeric' autocomplete='one-time-code' minlength='6' maxlength='6'></label>"+
                "<button type='submit'>Xác nhận kích hoạt</button></form><p><a href='/'>Quay lại cổng thí sinh</a></p>");
        }
        catch(ArgumentException){return Results.Redirect("/?error=1");}
        catch(IntakeClosedException){return Results.Redirect("/?closed=1");}
        catch(InvalidOperationException){return Results.Redirect("/?error=1");}
        catch(Microsoft.Data.Sqlite.SqliteException){return Results.Redirect("/?error=1");}
        catch(Microsoft.Data.SqlClient.SqlException){return Results.Redirect("/?error=1");}
    }
    public static async Task<IResult> ConfirmCandidate(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory,CandidateStartOtp otp,RegistrationMonitor monitor)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var f=await c.Request.ReadFormAsync();
            var verified=otp.Confirm(f["ticket"].ToString(),f["otp"].ToString().Trim(),out var intake);
            if(verified is null)
            {
                monitor.Record(intake,RegistrationEvent.OtpRejected);
                return Results.Redirect("/?error=1");
            }
            var store=directory.Resolve(verified.IntakeId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var ticket=store.TryRedeemCandidateInvitation(verified.Digest,verified.Phone);
            if(ticket is null)
            {
                monitor.Record(store.IntakeId,RegistrationEvent.InvitationRejected);
                return Results.Redirect("/?error=1");
            }
            monitor.Record(store.IntakeId,RegistrationEvent.Activated);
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
        catch(Microsoft.Data.SqlClient.SqlException){return Results.Redirect("/?error=1");}
    }
    public static async Task<IResult> AccessCandidate(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory,RegistrationMonitor monitor)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var form=await c.Request.ReadFormAsync();
            var store=directory.Resolve(form["intake"].ToString());
            var own=store.ResolveCandidateAccess(form["receipt"].ToString());
            if(own is null)
            {
                monitor.Record(store.IntakeId,RegistrationEvent.LookupRejected);
                return Results.Redirect("/?error=1");
            }
            var principal=accounts.OpenCandidateSession(own,store.IntakeId);
            if(principal is null)return Results.Redirect("/?error=1");
            await SetCandidateSession(c,principal);
            monitor.Record(store.IntakeId,RegistrationEvent.Reopened);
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
        return ThanhAuthPage(c,"Đăng nhập cán bộ",error+"<p>Chỉ cán bộ tuyển sinh và quản trị viên dùng tài khoản.</p>"
            +"<form class=\"fields\" method=\"post\" action=\"/login\">"+Token(c,csrf)+IntakeSelect(directory)
            +"<label>Tài khoản<span class=\"input-icon\">"+Ui.IconSvg("user")+"<input name=\"username\" autocomplete=\"username\" autocapitalize=\"none\" spellcheck=\"false\" required maxlength=\"64\" placeholder=\"Nhập tên đăng nhập\"></span></label>"
            +"<label>Mật khẩu<span class=\"input-icon\">"+Ui.IconSvg("key")+"<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\" placeholder=\"Nhập mật khẩu\"></span></label>"
            +"<label>Mã xác thực 6 số<span class=\"input-icon\">"+Ui.IconSvg("shield")+"<input name='otp' inputmode='numeric' autocomplete='one-time-code' maxlength='6' placeholder='Nhập mã trên điện thoại'></span></label>"
            +"<small class=\"auth-mode\">"+mode+"</small><button type='submit'>Đăng nhập</button></form>"
            +"<p class=\"auth-switch\"><a href='/activate'>Kích hoạt tài khoản được mời</a></p>"
            +"<p class=\"muted\"><a href=\"/huong-dan.html\">Lần đầu sử dụng? Xem hướng dẫn theo vai trò</a> · <a href=\"/\">Về cổng thí sinh (không cần tài khoản)</a></p>",staff:true);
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
