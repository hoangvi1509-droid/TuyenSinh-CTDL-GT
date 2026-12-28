using Microsoft.AspNetCore.Antiforgery;
using System.Data.Common;

namespace TuyenSinh.Web.Services;

public static partial class AuthPages
{
    public static IResult RecoveryDesk(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        try
        {
            accounts.RequireAdmin(c.User);
            var store=directory.For(c.User);
            var message=c.Request.Query.ContainsKey("error")
                ? "<p role='alert' class='notice'>Chưa thể cấp mã. Kiểm tra đợt, tên đăng nhập, căn cước mẫu và xác nhận của quản trị viên.</p>" : "";
            return Page(c,"Hỗ trợ khôi phục tài khoản",message+
                "<p>Đợt đang quản lý · <strong>"+E(store.CurrentIntake().Name)+"</strong></p>"+
                "<p>Chỉ cấp mã sau khi đã đối chiếu trực tiếp người đề nghị với hồ sơ sơ tuyển mẫu. Không nhập dữ liệu thật.</p>"+
                "<form class='fields' method='post' action='/admin/candidate-recovery'>"+Token(c,csrf)+
                "<input type='hidden' name='intake' value='"+store.IntakeId+"'>"+
                "<label>Tên đăng nhập thí sinh<input name='username' required maxlength='32' autocomplete='off'></label>"+
                "<label>Mã căn cước mẫu<input name='identity' required maxlength='64' placeholder='CC-MAU-…' autocomplete='off'></label>"+
                "<label class='check'><input type='checkbox' name='verified' value='yes' required>Tôi đã đối chiếu người đề nghị và xác nhận đúng hồ sơ mẫu.</label>"+
                "<p>Mã mới sẽ thay mã hỗ trợ trước. Thao tác này được ghi vào nhật ký.</p>"+
                "<button type='submit'>Cấp mã hỗ trợ</button></form><p><a href='/staff'>Về trang quản trị</a></p>");
        }
        catch(UnauthorizedAccessException){return Results.Forbid();}
        catch(DbException){return Page(c,"Chưa thể truy cập dữ liệu","<a href='/staff'>Về trang quản trị</a>",503);}
    }

    public static async Task<IResult> GrantRecovery(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        const string retry="/admin/candidate-recovery?error=1";
        try
        {
            var f=await c.Request.ReadFormAsync();
            accounts.RequireAdmin(c.User);
            var store=directory.For(c.User);
            if(f["intake"].ToString()!=store.IntakeId.ToString())return Results.Redirect(retry);
            var issued=store.IssueAssistedCode(c.User,accounts,f["username"].ToString(),
                f["identity"].ToString(),f["verified"].ToString()=="yes");
            if(issued is null)return Results.Redirect(retry);
            return Page(c,"Đã cấp mã hỗ trợ",
                "<p>Trao riêng mã này cho thí sinh vừa xác minh. Chỉ dùng một lần trước "+
                issued.Until.ToOffset(Intake.Vietnam).ToString("HH:mm:ss dd/MM/yyyy")+" (giờ Việt Nam).</p>"+
                "<label>Mã hỗ trợ<input id='support-code' readonly autocomplete='off' value='"+E(issued.Value)+"'></label>"+
                "<p>Thí sinh vào Quên mật khẩu? → Dùng mã hỗ trợ, chọn đúng đợt rồi tự đặt mật khẩu mới.</p>"+
                "<p><a href='/staff'>Về trang quản trị</a></p>");
        }
        catch(UnauthorizedAccessException){return Results.Forbid();}
        catch(DbException){return Results.Redirect(retry);}
    }
}
