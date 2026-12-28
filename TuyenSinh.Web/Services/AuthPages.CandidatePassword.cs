using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace TuyenSinh.Web.Services;

public static partial class AuthPages
{
    private const string PasswordFields="""
        <label>Mật khẩu mới<input type="password" name="password" autocomplete="new-password" minlength="10" maxlength="128" required placeholder="10–128 ký tự"></label>
        <label>Nhập lại mật khẩu mới<input type="password" name="confirm" autocomplete="new-password" minlength="10" maxlength="128" required></label>
        <p>Hãy dùng mật khẩu khác mật khẩu hiện tại. Khi lưu, mọi phiên của hồ sơ này sẽ kết thúc và mã tra cứu cũ sẽ hết hiệu lực.</p>
        """;

    private static IResult PasswordSaved(HttpContext c,CandidateReceipt result)
        => Page(c,"Đã cập nhật mật khẩu",
            "<p>Hãy lưu mã tra cứu mới trước khi đăng nhập lại. Mã này chỉ hiển thị một lần và có thể mở hồ sơ. Không gửi mã cho người khác.</p>"+
            "<label>Mã tra cứu mới<input id='new-receipt' readonly autocomplete='off' value='"+WebUtility.HtmlEncode(result.AccessCode)+"'></label>"+
            "<p class='auth-switch'><a href='/'>Đăng nhập lại</a></p>");

    public static IResult CandidatePassword(HttpContext c,IAntiforgery csrf,IntakeDirectory directory,DemoAccounts accounts)
    {
        const string back="<p class='auth-switch'><a href='/candidate/ho-so'>Về hồ sơ</a></p>";
        try
        {
            var owner=accounts.RequireCandidate(c.User);
            var key=directory.For(c.User).CandidateUsername(owner);
            if(key is null)return Page(c,"Hồ sơ dùng mã tra cứu","<p>Hồ sơ này chưa có tài khoản. Hãy tiếp tục sử dụng mã tra cứu bí mật đã cấp.</p>"+back);
            string error=c.Request.Query.ContainsKey("error")
                ? "<p class='notice' role='alert'>Chưa đổi được mật khẩu. Kiểm tra mật khẩu hiện tại và hai lần nhập mật khẩu mới.</p>" : "";
            return Page(c,"Đổi mật khẩu",error+"<p>Tên đăng nhập <strong>"+WebUtility.HtmlEncode(key)+"</strong></p>"+
                "<form class='fields' method='post' action='/candidate/password'>"+Token(c,csrf)+
                "<label>Mật khẩu hiện tại<input name='current' type='password' autocomplete='current-password' maxlength='128' required></label>"+
                PasswordFields+"<button type='submit'>Lưu mật khẩu mới</button></form>"+back);
        }
        catch(UnauthorizedAccessException){return Results.Redirect("/");}
        catch(DbException){return Page(c,"Chưa thể mở tài khoản","<p>Hãy thử lại sau.</p>"+back,503);}
    }

    public static async Task<IResult> ChangePassword(HttpContext c,IAntiforgery csrf,IntakeDirectory directory,DemoAccounts accounts)
    {
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        try
        {
            var f=await c.Request.ReadFormAsync();
            var owner=accounts.RequireCandidate(c.User);
            var store=directory.For(c.User);
            var result=store.ChangeCandidatePassword(owner,f["current"].ToString(),f["password"].ToString(),f["confirm"].ToString());
            if(result is null)return Results.Redirect("/candidate/password?error=1");
            accounts.ForgetCandidateSessions(owner,store.IntakeId);
            await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return PasswordSaved(c,result);
        }
        catch(UnauthorizedAccessException){return Results.Redirect("/");}
        catch(DbException){return Results.Redirect("/candidate/password?error=1");}
    }

    public static IResult ForgotPassword(HttpContext c,IAntiforgery csrf,IntakeDirectory directory)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect("/");
        string error=c.Request.Query.ContainsKey("error")
            ? "<p class='notice' role='alert'>Chưa thể đặt lại mật khẩu. Kiểm tra đợt, tên đăng nhập, mã tra cứu và hai lần nhập mật khẩu mới.</p>" : "";
        return Page(c,"Đặt lại mật khẩu",error+
            "<p>Dùng mã tra cứu bí mật đã lưu khi đăng ký hoặc đổi mật khẩu. Mã hồ sơ, mã kích hoạt và biên nhận không dùng được ở đây.</p>"+
            "<form class='fields' method='post' action='/candidate/recover'>"+Token(c,csrf)+IntakeSelect(directory)+
            "<label>Tên đăng nhập<input name='username' required maxlength='32' autocomplete='username'></label>"+
            "<label>Mã tra cứu bí mật<input type='password' name='receipt' required minlength='32' maxlength='32' placeholder='Mã 32 ký tự' autocomplete='off'></label>"+
            PasswordFields+"<button type='submit'>Đặt lại mật khẩu</button></form>"+
            "<p class='auth-switch'><a href='/'>Quay lại đăng nhập</a></p>");
    }

    public static async Task<IResult> ResetPassword(HttpContext c,IAntiforgery csrf,IntakeDirectory directory,DemoAccounts accounts,RegistrationMonitor monitor)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.StatusCode(403);
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        const string retry="/candidate/recover?error=1";
        try
        {
            var f=await c.Request.ReadFormAsync();
            var store=directory.Resolve(f["intake"].ToString());
            var result=store.RecoverCandidatePassword(f["username"].ToString(),f["receipt"].ToString(),
                f["password"].ToString(),f["confirm"].ToString());
            if(result is null)
            {
                monitor.Record(store.IntakeId,RegistrationEvent.LookupRejected);
                return Results.Redirect(retry);
            }
            accounts.ForgetCandidateSessions(result.Identity,store.IntakeId);
            return PasswordSaved(c,result);
        }
        catch(InvalidOperationException){return Results.Redirect(retry);}
        catch(DbException){return Results.Redirect(retry);}
    }
}
