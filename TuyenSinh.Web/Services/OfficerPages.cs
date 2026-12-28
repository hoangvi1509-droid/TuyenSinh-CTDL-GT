using Microsoft.AspNetCore.Antiforgery;
using System.Net;

namespace TuyenSinh.Web.Services;

public static partial class AuthPages
{
    public static IResult Activation(HttpContext c,IAntiforgery csrf)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect("/logout");
        string error=c.Request.Query.ContainsKey("error")?"<p role='alert'>Chưa kích hoạt. Kiểm tra lời mời, thời hạn, mật khẩu và mã điện thoại. Khi thử lại hãy dùng khóa thiết lập mới.</p>":"";
        return Page(c,"Kích hoạt tài khoản",error+"<p>Chỉ dùng lời mời được cấp riêng. Không chia sẻ mã hoặc chụp màn hình khóa thiết lập.</p>"+
            "<form method='post' action='/activate' class='fields'>"+Token(c,csrf)+
            "<label>Tài khoản<input required name='username' autocomplete='username' maxlength='32'></label>"+
            "<label>Mã mời<input required type='password' name='invite' autocomplete='off' maxlength='128'></label>"+
            "<button type='submit'>Thiết lập xác thực</button></form><a href='/login'>Về đăng nhập</a>");
    }

    public static async Task<IResult> Enroll(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        if(c.User.Identity?.IsAuthenticated==true)return Results.Redirect("/logout");
        if(!c.Request.HasFormContentType)return Results.BadRequest();
        try{await csrf.ValidateRequestAsync(c);}catch(AntiforgeryValidationException){return Results.BadRequest("Mở lại trang kích hoạt.");}
        var f=await c.Request.ReadFormAsync();
        if(f.ContainsKey("ticket"))
        {
            if(f["password"].ToString()==f["repeat"].ToString() &&
                accounts.FinishEnrollment(f["ticket"].ToString(),f["password"].ToString(),f["otp"].ToString()))
                return Results.Redirect("/login?ready=1");
        }
        else if(accounts.BeginEnrollment(f["username"].ToString(),f["invite"].ToString()) is OfficerSetup setup)
        {
            return Page(c,"Liên kết điện thoại","<p>Trong ứng dụng xác thực, thêm tài khoản <strong>"+WebUtility.HtmlEncode(setup.Name)+
                "</strong> bằng khóa bên dưới. Chọn mã theo thời gian, 6 chữ số, 30 giây. Hoàn tất trong 5 phút và trước khi lời mời hết hạn.</p>"+
                "<code id='setup-key' style='overflow-wrap:anywhere'>"+setup.Secret+"</code>"+
                "<form class='fields' method='post' action='/activate'>"+Token(c,csrf)+
                "<input type='hidden' name='ticket' value='"+WebUtility.HtmlEncode(setup.Ticket)+"'>"+
                "<label>Mật khẩu mới<span class='pw-field'><input name='password' required type='password' autocomplete='new-password' minlength='12' maxlength='128' placeholder='Từ 12 ký tự'>"+PasswordToggle+"</span></label>"+
                "<label>Nhập lại mật khẩu<span class='pw-field'><input name='repeat' required type='password' autocomplete='new-password' minlength='12' maxlength='128'>"+PasswordToggle+"</span></label>"+
                "<label>Mã trên điện thoại<input name='otp' required autocomplete='one-time-code' inputmode='numeric' maxlength='6'></label>"+
                "<button type='submit'>Kích hoạt tài khoản</button></form>");
        }
        return Results.Redirect("/activate?error=1");
    }
}
