using Microsoft.AspNetCore.Diagnostics;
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
        // Only one intake to choose from: keep the form as short as the original and send it along.
        var all=directory.All();
        if(all.Count()==1 && (!start || all.First().Accepts(now)))
            return "<input type='hidden' name='intake' value='"+all.First().Id+"'>";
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
        string alert=error==""?"":"<p class='portal-alert' role='alert'>"+error+"</p>";
        const string back="<p class='auth-switch'>Đã có tài khoản? <a href='/'>Đăng nhập</a></p>";
        string body;
        if(signup)
        {
            body="<p>Tạo tài khoản để nộp phiếu và theo dõi hồ sơ. Chỉ nhập thông tin giả.</p>"+
                "<form class='fields register-form' method='post' action='/candidate/start'>"+token+IntakeSelect(directory,true)+
                "<label>Tên đăng nhập<input name='username' autocomplete='username' autocapitalize='none' spellcheck='false' minlength='4' maxlength='32' pattern='[A-Za-z0-9][A-Za-z0-9._\\-]{3,31}' required aria-describedby='name-help'><small id='name-help' class='field-hint'>4–32 ký tự: chữ không dấu, số, dấu . _ -</small></label>"+
                "<label>Mã kích hoạt<input name='invite' type='password' autocomplete='off' minlength='32' maxlength='32' required aria-describedby='invite-help'><small id='invite-help' class='field-hint'>Mã 32 ký tự do cán bộ tuyển sinh cấp.</small></label>"+
                "<label>Mật khẩu<span class='pw-field'><input name='password' type='password' autocomplete='new-password' minlength='10' maxlength='128' required aria-describedby='password-help'>"+PasswordToggle+"</span><small id='password-help' class='field-hint'>Ít nhất 10 ký tự.</small></label>"+
                "<label>Nhập lại mật khẩu<span class='pw-field'><input name='confirm' type='password' autocomplete='new-password' minlength='10' maxlength='128' required>"+PasswordToggle+"</span></label>"+
                "<button type='submit'>Tạo tài khoản</button></form>"+back;
        }
        else if(lookup)
        {
            body="<p>Dùng mã bí mật bạn nhận được khi mở hồ sơ.</p>"+
                "<form class='fields' method='post' action='/candidate/access'>"+token+IntakeSelect(directory)+
                "<label>Mã tra cứu<span class='input-icon'>"+Ui.IconSvg("key")+"<input name='receipt' type='password' autocomplete='off' minlength='32' maxlength='32' required placeholder='Nhập mã 32 ký tự'></span></label>"+
                "<button type='submit'>Mở hồ sơ của tôi</button></form><p class='auth-switch'><a href='/'>Quay lại đăng nhập</a></p>";
        }
        else
        {
            body="<p>Dành cho thí sinh.</p>"+
                "<form class='fields' method='post' action='/candidate/access'>"+token+IntakeSelect(directory)+UserAndPassword()+
                "<button type='submit'>Đăng nhập</button></form>"+
                "<p class='auth-switch'>Chưa có tài khoản? <a href='/?register=1'>Đăng ký tài khoản thí sinh</a></p>"+
                "<p class='muted'><a href='/candidate/recover'>Quên mật khẩu?</a> · <a href='/?lookup=1'>Mở hồ sơ bằng mã tra cứu</a></p>";
        }
        return ThanhAuthPage(c,signup?"Đăng ký tài khoản thí sinh":lookup?"Tra cứu hồ sơ":"Đăng nhập",alert+body+
            "<p class='muted'><a href='/login'>Cán bộ đăng nhập</a> · <a href='/huong-dan.html#thi-sinh'>Hướng dẫn</a></p>",candidateLanding:true,wide:signup);
    }
    private static string UserAndPassword()=>
        "<label>Tên đăng nhập<span class=\"input-icon\">"+Ui.IconSvg("user")+"<input name=\"username\" autocomplete=\"username\" autocapitalize=\"none\" spellcheck=\"false\" required maxlength=\"64\" placeholder=\"Nhập tên đăng nhập\"></span></label>"
        +"<label>Mật khẩu<span class=\"input-icon pw-field\">"+Ui.IconSvg("key")+"<input type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"128\" placeholder=\"Nhập mật khẩu\">"+PasswordToggle+"</span></label>";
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
        string error=c.Request.Query.ContainsKey("error")?"<p class=\"portal-alert\" role=\"alert\">Không đăng nhập được. Kiểm tra tài khoản và quyền vào đợt đã chọn.</p>":"";
        if(c.Request.Query.ContainsKey("ready"))error="<p role='status'>Đã kích hoạt. Đợi mã mới trên điện thoại rồi đăng nhập đúng đợt.</p>";
        string code="<label>Mã xác thực 6 số<span class=\"input-icon\">"+Ui.IconSvg("shield")+"<input name='otp' inputmode='numeric' autocomplete='one-time-code' maxlength='6' placeholder='Nhập mã trên điện thoại'></span></label>";
        // Sample accounts leave the code empty, so it stays folded unless sample accounts are switched off.
        code=accounts.PersonalOnly?code:"<details class=\"auth-code\"><summary>Tài khoản có mã xác thực trên điện thoại</summary>"+code+"</details>";
        return ThanhAuthPage(c,"Đăng nhập",error+"<p>Dành cho cán bộ tuyển sinh và quản trị viên.</p>"
            +"<form class=\"fields\" method=\"post\" action=\"/login\">"+Token(c,csrf)+IntakeSelect(directory)+UserAndPassword()+code
            +"<button type='submit'>Đăng nhập</button></form>"
            +"<p class=\"auth-switch\">Bạn là thí sinh? <a href=\"/\">Về trang thí sinh</a></p>"
            +"<p class=\"muted\">Tài khoản cán bộ do quản trị viên cấp. <a href='/activate'>Kích hoạt tài khoản được mời</a> · <a href=\"/huong-dan.html\">Hướng dẫn</a></p>",staff:true);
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
    /// <summary>Unknown address opened in the browser. Other 404s (files, API calls) stay empty.</summary>
    public static async Task NotFoundPage(StatusCodeContext s)
    {
        var c=s.HttpContext;
        if(c.Response.StatusCode!=404 || !HttpMethods.IsGet(c.Request.Method) || !c.Request.Headers.Accept.ToString().Contains("text/html"))return;
        await ThanhAuthPage(c,"Không tìm thấy trang","<p>Địa chỉ này không tồn tại hoặc đã được đổi.</p><p class='auth-switch'><a href='/'>Về trang thí sinh</a> · <a href='/login'>Cán bộ đăng nhập</a></p>",404,candidateLanding:true).ExecuteAsync(c);
    }
    public static IResult Denied(HttpContext c)=>Page(c,"Không có quyền truy cập","<p role=\"alert\">Vai trò hiện tại không có quyền mở khu vực này.</p><p><a href=\""+(c.User.IsInRole(AdmissionRoles.Candidate)?"/candidate/ho-so":"/staff")+"\">Về khu vực của bạn</a> · <a href=\"/logout\">Đổi tài khoản</a></p>",403);
}
