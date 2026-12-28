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
}
