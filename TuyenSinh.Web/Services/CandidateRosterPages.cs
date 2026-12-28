using Microsoft.AspNetCore.Antiforgery;
using System.Net;
using System.Text;

namespace TuyenSinh.Web.Services;

public static partial class AuthPages
{
    private static string E(string x)=>WebUtility.HtmlEncode(x);
    public static IResult RosterTemplate(HttpContext c,DemoAccounts accounts)
    {
        try{accounts.RequireAdmin(c.User);}catch(UnauthorizedAccessException){return Results.Forbid();}
        return Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(CandidateRosterImport.Template)).ToArray(),"text/csv; charset=utf-8","DanhSachSoTuyen_Mau.csv");
    }
    public static IResult RosterPage(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        try
        {
            accounts.RequireAdmin(c.User);
            string raw=c.Request.Query["intake"].ToString();
            return RenderRoster(c,csrf,directory,directory.Resolve(raw));
        }
        catch(UnauthorizedAccessException){return Results.Forbid();}
        catch(InvalidOperationException){return Results.BadRequest("Không tìm thấy đợt.");}
    }

    public static async Task<IResult> IssueRoster(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        try{accounts.RequireAdmin(c.User);}catch(UnauthorizedAccessException){return Results.Forbid();}
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        SqliteWorkspaceStore? store=null;
        try
        {
            var form=await c.Request.ReadFormAsync();
            store=directory.Resolve(form["intake"].ToString());
            var file=form.Files.GetFile("upload");
            if(file is not null && file.Length>0 && !string.IsNullOrWhiteSpace(form["rows"].ToString()))
                throw new ArgumentException("Chọn một cách: tải tệp hoặc dán bảng.");
            var data=file is not null && file.Length>0
                ?await CandidateRosterImport.ParseFile(file,c.RequestAborted):CandidateRosterImport.ParseText(form["rows"].ToString());
            accounts.RequireAdmin(c.User);
            var issued=store.IssueCandidateInvites(data,c.User.Identity!.Name!,form["replace"].ToString()=="yes");
            return RenderRoster(c,csrf,directory,store,issued);
        }
        catch(UnauthorizedAccessException){return Results.Forbid();}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or InvalidDataException or System.Xml.XmlException or Microsoft.Data.Sqlite.SqliteException or Microsoft.Data.SqlClient.SqlException)
        {
            string error=ex is ArgumentException or InvalidOperationException?ex.Message:"Không đọc hoặc lưu được danh sách; không nhập lại khi chưa kiểm tra dữ liệu.";
            return store is null?Results.BadRequest("Kiểm tra đợt tuyển sinh."):RenderRoster(c,csrf,directory,store,error:error);
        }
    }
    private static IResult RenderRoster(HttpContext c,IAntiforgery csrf,IntakeDirectory directory,SqliteWorkspaceStore store,List<CandidateInvitation>? issued=null,string? error=null)
    {
        var sb=new StringBuilder();
        sb.Append("<p>Quản trị viên · chỉ nhập danh sách mẫu đã được cán bộ xác minh. Mỗi mã căn cước mẫu chỉ được kích hoạt một lần mỗi đợt.</p>");
        sb.Append("<p><a href='/staff'>Về trang cán bộ</a> · <a href='/admin/candidate-roster/template'>Tải mẫu Excel (CSV)</a></p>");
        var choices=directory.All().Select(x=>$"<option value='{x.Id}'"+(x.Id==store.IntakeId?" selected":"")+">"+E(x.Name)+"</option>");
        sb.Append("<form class='fields' method='get' action='/admin/candidate-roster'><label>Đợt tuyển sinh<select name='intake'>"+string.Concat(choices)+"</select></label><button type='submit'>Xem danh sách</button></form>");
        if(error is not null)sb.Append("<p class='notice' role='alert'>"+E(error)+"</p>");
        if(issued is not null)
        {
            sb.Append("<p class='notice' role='status'>Đã cấp "+issued.Count+" mã. Mã bí mật chỉ hiển thị một lần; gửi riêng cho đúng người.</p><div class='tablewrap' tabindex='0' role='region' aria-label='Mã vừa cấp'><table><thead><tr><th>Mã căn cước mẫu</th><th>Điện thoại</th><th>Mã kích hoạt</th></tr></thead><tbody>");
            foreach(var row in issued)sb.Append("<tr data-identity='"+E(row.IdentityCode)+"'><td>"+E(row.IdentityCode)+"</td><td>"+E(row.Phone)+"</td><td><code class='issued-code'>"+row.Code+"</code></td></tr>");
            sb.Append("</tbody></table></div>");
        }
        sb.Append("<h2>Nhập danh sách và cấp mã</h2><p>Excel (.xlsx), CSV, TSV hoặc dán hai cột từ Excel. Tiêu đề: CCCD_MAU, DIEN_THOAI_MAU; cột điện thoại chọn Text. Tối đa 500 thí sinh/đợt.</p>"+
            "<form class='fields' method='post' action='/admin/candidate-roster' enctype='multipart/form-data'>"+Token(c,csrf)+
            "<input type='hidden' name='intake' value='"+store.IntakeId+"'>"+
            "<label>Tệp danh sách<input type='file' name='upload' accept='.xlsx,.csv,.tsv'></label>"+
            "<label>Hoặc dán bảng Excel<textarea name='rows' rows='4' maxlength='65536' placeholder='CCCD_MAU,DIEN_THOAI_MAU'></textarea></label>"+
            "<label class='check'><input type='checkbox' name='replace' value='yes'>Cấp lại mã chưa kích hoạt (vô hiệu mã cũ)</label>"+
            "<button type='submit'>Cấp mã kích hoạt</button></form><hr><h2>Danh sách đã duyệt · "+E(store.CurrentIntake().Name)+"</h2>");
        var rows=store.CandidateRoster();
        sb.Append("<p>"+rows.Count+" thí sinh · "+rows.Count(x=>x.Activated)+" đã kích hoạt</p><div class='tablewrap' tabindex='0' role='region' aria-label='Danh sách đã duyệt'><table><thead><tr><th>Mã căn cước mẫu</th><th>Điện thoại</th><th>Trạng thái</th><th>Hạn mã</th></tr></thead><tbody>");
        foreach(var row in rows)
            sb.Append("<tr><td>"+E(row.IdentityCode)+"</td><td>"+E(row.Phone)+"</td><td>"+(row.Activated?"Đã kích hoạt":row.Expires<=DateTimeOffset.UtcNow?"Hết hạn":"Chưa kích hoạt")+"</td><td>"+row.Expires.ToOffset(Intake.Vietnam).ToString("dd/MM/yyyy HH:mm")+"</td></tr>");
        sb.Append("</tbody></table></div>");
        return Page(c,"Quản lý danh sách sơ tuyển",sb.ToString(),error is null?200:400);
    }
}
