using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Net;
using System.Security.Claims;
using TuyenSinh.Web.Components;

namespace TuyenSinh.Web.Services;

public static partial class AuthPages
{
    /// <summary>Eye button inside a password box. Hidden until /password-toggle.js runs, so it never shows as a dead button.</summary>
    private const string PasswordToggle="<button type=\"button\" class=\"pw-toggle\" aria-label=\"Hiện mật khẩu\" aria-pressed=\"false\" title=\"Hiện mật khẩu\" hidden>"
        +"<svg class=\"pw-eye\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\" focusable=\"false\"><path d=\"M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/></svg>"
        +"<svg class=\"pw-eye-off\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\" focusable=\"false\"><path d=\"M10.6 5.1A10.4 10.4 0 0 1 12 5c6.4 0 10 7 10 7a17.6 17.6 0 0 1-2.9 3.9M6.6 6.6C3.8 8.4 2 12 2 12s3.6 7 10 7a9.7 9.7 0 0 0 5.4-1.6\"/><path d=\"M9.9 9.9a3 3 0 0 0 4.2 4.2\"/><path d=\"m3 3 18 18\"/></svg>"
        +"</button>";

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
        bool signup=c.Request.Query.ContainsKey("register") || c.Request.Query.ContainsKey("closed");
        bool lookup=c.Request.Query.ContainsKey("lookup");
        string error=c.Request.Query["error"].ToString() switch
        {
            "fields"=>"Tên đăng nhập phải có 4–32 ký tự hợp lệ. Mật khẩu cần 10–128 ký tự và hai lần nhập phải giống nhau.",
            "invite"=>"Kiểm tra lại đợt và mã kích hoạt. Mã có thể đã hết hạn hoặc đã dùng.",
            "otp"=>"OTP sai hoặc hết hạn. Vui lòng đăng ký lại với mã kích hoạt chưa dùng.",
            "taken"=>"Tên đăng nhập đã được dùng hoặc mã kích hoạt không còn hiệu lực. Kiểm tra mã và chọn tên khác.",
            "receipt"=>"Không mở được hồ sơ. Kiểm tra lại đợt và mã tra cứu.",
            "1"=>"Không đăng nhập được. Kiểm tra đợt tuyển sinh, tên đăng nhập và mật khẩu.",
            "busy"=>"Chưa thể tạo tài khoản. Vui lòng thử lại sau.",
            _=>""
        };
        if(c.Request.Query.ContainsKey("closed"))error="Đợt đã ngừng nhận phiếu mới. Bạn vẫn có thể đăng nhập để xem hồ sơ.";
        string alert=error==""?"":"<p class='notice' role='alert'>"+error+"</p>";
        const string back="<p class='auth-switch'><a href='/'>Quay lại đăng nhập</a></p>";
        string body;
        if(signup)
        {
            body="<p>Chọn đợt có tên trong danh sách sơ tuyển. Hãy dùng mật khẩu riêng cho bản thử nghiệm.</p>"+
                "<form class='fields' method='post' action='/candidate/start'>"+token+IntakeSelect(directory,true)+
                "<label>Tên đăng nhập<input name='username' autocomplete='username' minlength='4' maxlength='32' pattern='[A-Za-z0-9][A-Za-z0-9._\\-]{3,31}' required placeholder='Ví dụ minh.anh26' aria-describedby='name-help'></label>"+
                "<small id='name-help'>4–32 ký tự, bắt đầu bằng chữ không dấu hoặc số. Có thể dùng dấu chấm, gạch dưới và gạch ngang.</small>"+
                "<label>Mật khẩu<span class='pw-field'><input name='password' type='password' autocomplete='new-password' minlength='10' maxlength='128' required placeholder='Từ 10 đến 128 ký tự'>"+PasswordToggle+"</span></label>"+
                "<label>Nhập lại mật khẩu<span class='pw-field'><input name='confirm' type='password' autocomplete='new-password' minlength='10' maxlength='128' required>"+PasswordToggle+"</span></label>"+
                "<label>Mã kích hoạt do cán bộ cấp<input name='invite' type='password' autocomplete='off' minlength='32' maxlength='32' required placeholder='Nhập mã 32 ký tự'></label>"+
                "<button type='submit'>Tiếp tục xác thực OTP</button></form>"+back;
        }
        else if(lookup)
        {
            body="<p>Dùng mã bí mật đã nhận khi mở hồ sơ, kể cả hồ sơ tạo trước V9.4.</p>"+
                "<form class='fields' method='post' action='/candidate/access'>"+token+IntakeSelect(directory)+
                "<label>Mã tra cứu bí mật<input name='receipt' type='password' autocomplete='off' minlength='32' maxlength='32' required></label>"+
                "<button type='submit'>Mở hồ sơ của tôi</button></form>"+back;
        }
        else
        {
            body="<p>Đăng nhập để nhập phiếu, bổ sung giấy tờ và xem tiến độ.</p>"+
                "<form class='fields' method='post' action='/candidate/access'>"+token+IntakeSelect(directory)+
                "<label>Tên đăng nhập<input name='username' autocomplete='username' required maxlength='32' placeholder='Nhập tên đăng nhập'></label>"+
                "<label>Mật khẩu<span class='pw-field'><input name='password' type='password' autocomplete='current-password' required maxlength='128' placeholder='Nhập mật khẩu'>"+PasswordToggle+"</span></label>"+
                "<button type='submit'>Đăng nhập</button></form>"+
                "<p class='auth-switch'>Chưa có tài khoản? <a href='/?register=1'><strong>Đăng ký tài khoản</strong></a></p>"+
                "<p class='auth-switch'><a href='/candidate/recover'>Quên mật khẩu?</a> · <a href='/?lookup=1'>Mở hồ sơ bằng mã tra cứu</a></p>";
        }
        return ThanhAuthPage(c,signup?"Đăng ký tài khoản":lookup?"Tra cứu hồ sơ":"Cổng thí sinh",alert+body+
            "<hr><p class='auth-switch'><a href='/huong-dan.html#thi-sinh'>Hướng dẫn thí sinh</a> · <a href='/login'>Cán bộ / Quản trị viên</a></p>",candidateLanding:true);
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
            var invitation=store.InvitationForSignup(f["invite"].ToString());
            if(invitation is null)
            {
                monitor.Record(store.IntakeId,RegistrationEvent.InvitationRejected);
                return Results.Redirect("/?register=1&error=invite");
            }
            var login=CandidateLogin.Create(f["username"].ToString(),f["password"].ToString(),f["confirm"].ToString());
            if(login is null)return Results.Redirect("/?register=1&error=fields");
            var challenge=otp.Issue(store.IntakeId,invitation.Value.Digest,invitation.Value.Phone,login);
            return Page(c,"Xác minh mã kích hoạt","<p>Xác nhận đăng ký tên <strong>"+WebUtility.HtmlEncode(login.Key)+"</strong> bằng mã dưới đây trong 3 phút.</p>"+
                "<p class='notice'>OTP mô phỏng, không gửi SMS thật: <strong id='activation-demo-otp'>"+challenge.Code+"</strong></p>"+
                "<form class='fields' method='post' action='/candidate/confirm-start'>"+Token(c,csrf)+
                "<input type='hidden' name='ticket' value='"+challenge.Ticket+"'>"+
                "<label>Mã OTP kích hoạt<input name='otp' required inputmode='numeric' autocomplete='one-time-code' minlength='6' maxlength='6'></label>"+
                "<button type='submit'>Xác nhận đăng ký</button></form><p><a href='/'>Quay lại cổng thí sinh</a></p>");
        }
        catch(ArgumentException){return Results.Redirect("/?register=1&error=busy");}
        catch(IntakeClosedException){return Results.Redirect("/?closed=1");}
        catch(InvalidOperationException){return Results.Redirect("/?register=1&error=busy");}
        catch(Microsoft.Data.Sqlite.SqliteException){return Results.Redirect("/?register=1&error=busy");}
        catch(Microsoft.Data.SqlClient.SqlException){return Results.Redirect("/?register=1&error=busy");}
    }
    public static async Task<IResult> ConfirmCandidate(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory,CandidateStartOtp otp,RegistrationMonitor monitor)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var f=await c.Request.ReadFormAsync();
            var verified=otp.Confirm(f["ticket"].ToString(),f["otp"].ToString().Trim(),out var intake);
            if(verified?.Login is null)
            {
                monitor.Record(intake,RegistrationEvent.OtpRejected);
                return Results.Redirect("/?register=1&error=otp");
            }
            var store=directory.Resolve(verified.IntakeId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var ticket=store.TryRedeemCandidateInvitation(verified.Digest,verified.Phone,verified.Login);
            if(ticket is null)
            {
                monitor.Record(store.IntakeId,RegistrationEvent.InvitationRejected);
                return Results.Redirect("/?register=1&error=taken");
            }
            monitor.Record(store.IntakeId,RegistrationEvent.Activated);
            var principal=accounts.OpenCandidateSession(ticket.Identity,store.IntakeId,c.Request.Headers.UserAgent.ToString());
            if(principal is not null)await SetCandidateSession(c,principal);
            string next=principal is null?"<p>Hiện chưa mở được phiên. Giữ mã bí mật và tra cứu lại từ trang chủ.</p><a class=\"guide-link\" href=\"/\">Về trang chủ</a>":"<a class=\"guide-link\" href=\"/candidate/ho-so\">Tiếp tục nhập phiếu</a>";
            return Page(c,"Đăng ký thành công","<p>Tên đăng nhập <strong>"+WebUtility.HtmlEncode(verified.Login.Key)+"</strong></p><p>Đợt tuyển sinh · "+WebUtility.HtmlEncode(store.CurrentIntake().Name)+"</p><p>Mã hồ sơ: <strong id=\"applicant-id\">"+WebUtility.HtmlEncode(ticket.Identity.ApplicantId)+"</strong></p>"+
                "<label>Mã tra cứu bí mật<input id=\"receipt-code\" readonly value=\""+WebUtility.HtmlEncode(ticket.AccessCode)+"\"></label>"+
                "<p>Lần sau hãy đăng nhập bằng tên và mật khẩu vừa tạo. Lưu riêng mã dự phòng này, mã chỉ hiển thị một lần. Không chia sẻ mã với người khác.</p>"+next);
        }
        catch(ArgumentException){return Results.Redirect("/?register=1&error=busy");}
        catch(IntakeClosedException){return Results.Redirect("/?closed=1");}
        catch(InvalidOperationException){return Results.Redirect("/?register=1&error=busy");}
        catch(Microsoft.Data.Sqlite.SqliteException){return Results.Redirect("/?register=1&error=busy");}
        catch(Microsoft.Data.SqlClient.SqlException){return Results.Redirect("/?register=1&error=busy");}
    }
    public static async Task<IResult> AccessCandidate(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory,RegistrationMonitor monitor)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var form=await c.Request.ReadFormAsync();
            var store=directory.Resolve(form["intake"].ToString());
            bool lookup=form.ContainsKey("receipt") && !form.ContainsKey("username") && !form.ContainsKey("password");
            string? stamp;
            var own=lookup ? store.ResolveCandidateAccess(form["receipt"].ToString(),out stamp)
                : store.AuthenticateCandidate(form["username"].ToString(),form["password"].ToString(),out stamp);
            if(own is null || stamp is null)
            {
                monitor.Record(store.IntakeId,RegistrationEvent.LookupRejected);
                return Results.Redirect(lookup?"/?lookup=1&error=receipt":"/?error=1");
            }
            var principal=accounts.OpenCandidateSession(own,store.IntakeId,c.Request.Headers.UserAgent.ToString());
            if(principal is null)return Results.Redirect("/?error=1");
            if(!store.CurrentCandidateStamp(own,stamp))
            {
                accounts.Revoke(principal);
                return Results.Redirect("/?error=1");
            }
            await SetCandidateSession(c,principal);
            monitor.Record(store.IntakeId,RegistrationEvent.Reopened);
            return Results.Redirect("/candidate/ho-so");
        }
        catch(System.Data.Common.DbException){return Results.Redirect("/?error=1");}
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
            +"<label>Mật khẩu<span class=\"input-icon pw-field\">"+Ui.IconSvg("key")+"<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\" placeholder=\"Nhập mật khẩu\">"+PasswordToggle+"</span></label>"
            +"<label>Mã xác thực 6 số<span class=\"input-icon\">"+Ui.IconSvg("shield")+"<input name='otp' inputmode='numeric' autocomplete='one-time-code' maxlength='6' placeholder='Nhập mã trên điện thoại'></span></label>"
            +"<small class=\"auth-mode\">"+mode+"</small><button type='submit'>Đăng nhập</button></form>"
            +"<p class=\"auth-switch\"><a href='/activate'>Kích hoạt tài khoản được mời</a></p>"
            +"<p class=\"muted\"><a href=\"/huong-dan.html\">Lần đầu sử dụng? Xem hướng dẫn theo vai trò</a> · <a href=\"/\">Về cổng thí sinh</a></p>",staff:true);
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
    public static IResult Logout(HttpContext c,IAntiforgery csrf)=>Page(c,"Kết thúc phiên","<p>Kết thúc phiên hiện tại. Thí sinh có thể đăng nhập lại bằng tài khoản hoặc mã tra cứu.</p><form method=\"post\" action=\"/logout\">"+Token(c,csrf)+"<button type=\"submit\">Xác nhận đăng xuất</button> <a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff")+"\">Hủy</a></form>");
    public static async Task<IResult> SignOut(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");}
        bool candidate=c.User.IsInRole(AdmissionRoles.Candidate);accounts.Revoke(c.User);await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect(candidate?"/":"/login");
    }
    public static IResult Denied(HttpContext c)=>Page(c,"Không có quyền truy cập","<p role=\"alert\">Vai trò hiện tại không có quyền mở khu vực này.</p><p><a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff")+"\">Về khu vực của bạn</a> · <a href=\"/logout\">Đổi tài khoản</a></p>",403);
}
