using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;

namespace TuyenSinh.Web.Services;

internal sealed record CandidateSessionView(Guid Reference,string Device,DateTimeOffset Started,DateTimeOffset Until,bool Current);

public sealed partial class DemoAccounts
{
    // Use labels only. The user agent is neither a trusted identifier nor a session credential.
    private static string DescribeDevice(string agent)
    {
        bool Has(string word)=>agent.Contains(word,StringComparison.OrdinalIgnoreCase);
        string system=Has("Android")?"Android":Has("iPhone")?"iPhone":Has("iPad")?"iPad":
            Has("Windows")?"Windows":Has("Macintosh")?"macOS":Has("Linux")?"Linux":"Thiết bị khác";
        string browser=Has("Edg/")||Has("EdgA/")||Has("EdgiOS/")?"Edge":Has("OPR/")?"Opera":
            Has("Firefox/")||Has("FxiOS/")?"Firefox":Has("Chrome/")||Has("CriOS/")?"Chrome":
            Has("Safari/")?"Safari":"Trình duyệt khác";
        return browser+" · "+system;
    }

    private Session CurrentCandidateSession(ClaimsPrincipal user)
    {
        var session=ActiveSession(user);
        if(session?.Role!=AdmissionRoles.Candidate || session.Candidate is null)
            throw new UnauthorizedAccessException();
        return session;
    }

    private static bool SameCandidate(Session a,Session b)=>
        a.Role==AdmissionRoles.Candidate && a.Intake==b.Intake && a.Candidate==b.Candidate;

    internal List<CandidateSessionView> CandidateDevices(ClaimsPrincipal user)
    {
        if(!user.IsInRole(AdmissionRoles.Candidate))throw new UnauthorizedAccessException();
        lock(gate)
        {
            var own=CurrentCandidateSession(user);
            return sessions.Where(s=>SameCandidate(s,own))
                .Select(s=>new CandidateSessionView(s.Reference,s.Device,s.Until-SessionDuration,s.Until,s.Id==own.Id))
                .OrderByDescending(s=>s.Current).ThenByDescending(s=>s.Started).ToList();
        }
    }

    internal int EndOtherSessions(ClaimsPrincipal user,Guid? reference)
    {
        if(!user.IsInRole(AdmissionRoles.Candidate))throw new UnauthorizedAccessException();
        lock(gate)
        {
            var own=CurrentCandidateSession(user);
            return sessions.RemoveAll(s=>SameCandidate(s,own) && s.Id!=own.Id &&
                (reference is null || s.Reference==reference));
        }
    }
}

public static partial class AuthPages
{
    public static IResult CandidateSessions(HttpContext c,IAntiforgery csrf,DemoAccounts accounts,IntakeDirectory directory)
    {
        try
        {
            var store=directory.For(c.User);
            var owner=accounts.RequireCandidate(c.User);
            var key=store.CandidateUsername(owner);
            var rows=accounts.CandidateDevices(c.User);
            var sb=new StringBuilder();
            sb.Append("<p>").Append(E(store.CurrentIntake().Name)).Append(" · ")
                .Append(E(key ?? owner.ApplicantId)).Append("</p>");
            sb.Append("<p>Mỗi dòng là một phiên đăng nhập. Tên thiết bị do trình duyệt cung cấp và có thể trùng. Thời gian theo giờ Việt Nam.</p>");
            if(c.Request.Query.ContainsKey("done"))
                sb.Append("<p class='notice' role='status'>Đã kết thúc phiên được chọn.</p>");
            else if(c.Request.Query.ContainsKey("stale"))
                sb.Append("<p class='notice' role='status'>Không còn phiên phù hợp để kết thúc.</p>");
            sb.Append("<form method='post' action='/candidate/sessions'>").Append(Token(c,csrf));
            foreach(var row in rows)
            {
                sb.Append("<hr><p><strong>").Append(E(row.Device)).Append("</strong>");
                if(row.Current)sb.Append(" · Đang dùng");
                sb.Append("<br>Đăng nhập lúc ").Append(row.Started.ToOffset(Intake.Vietnam).ToString("HH:mm:ss dd/MM/yyyy"))
                  .Append(" · Hết hạn lúc ").Append(row.Until.ToOffset(Intake.Vietnam).ToString("HH:mm:ss")).Append("</p>");
                if(!row.Current)
                    sb.Append("<button type='submit' class='secondary' name='target' value='").Append(row.Reference.ToString("N"))
                      .Append("'>Đăng xuất phiên này</button>");
            }
            if(rows.Count>1)sb.Append("<hr><button type='submit' name='target' value='others'>Đăng xuất tất cả phiên khác</button>");
            sb.Append("</form><hr><p>Nếu thấy phiên lạ, hãy kết thúc phiên đó và đổi mật khẩu để thay mã tra cứu.</p>");
            if(key!=null)sb.Append("<a href='/candidate/password'>Đổi mật khẩu</a> · ");
            sb.Append("<a href='/candidate/ho-so'>Về hồ sơ</a>");
            return Page(c,"Thiết bị đăng nhập",sb.ToString());
        }
        catch(UnauthorizedAccessException){return Results.Redirect("/");}
        catch(System.Data.Common.DbException){return Page(c,"Chưa tải được danh sách","<a href='/candidate/ho-so'>Về hồ sơ</a>",503);}
    }

    public static async Task<IResult> EndCandidateSessions(HttpContext c,IAntiforgery csrf,DemoAccounts accounts)
    {
        if(!await ValidForm(c,csrf))return Results.BadRequest("Phiên biểu mẫu không hợp lệ.");
        string target=(await c.Request.ReadFormAsync())["target"].ToString();
        Guid? reference=null;
        if(target!="others")
        {
            if(!Guid.TryParseExact(target,"N",out var parsed))return Results.BadRequest("Chọn một phiên.");
            reference=parsed;
        }
        try
        {
            int count=accounts.EndOtherSessions(c.User,reference);
            return Results.Redirect(count>0?"/candidate/sessions?done=1":"/candidate/sessions?stale=1");
        }
        catch(UnauthorizedAccessException){return Results.Redirect("/");}
    }
}
