using TuyenSinh.Web.Components;

namespace TuyenSinh.Web.Services;

public static partial class AuthPages
{
    // Presentation from John Thanh (bf85a36 / 1bb248b); the V9 identity flow remains in AuthPages.cs.
    /// <summary>Line drawing of an academy building with the flag, drawn for this page (not a copy of any real photo).
    /// Sits behind the left panel's text; purely decorative.</summary>
    private const string CampusArt="<svg class=\"auth-campus\" viewBox=\"0 0 640 220\" aria-hidden=\"true\" focusable=\"false\" preserveAspectRatio=\"xMidYMax meet\">"
        +"<g fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.4\" stroke-linejoin=\"round\">"
        // ground, steps
        +"<path d=\"M0 214H640\"/><path d=\"M150 214v-8h340v8M162 206v-7h316v7\"/>"
        // side wings with window grid
        +"<path d=\"M40 199V128h150v71M450 199V128h150v71M30 128h170M440 128h170\"/>"
        +"<path d=\"M58 144h18v14H58zM92 144h18v14H92zM126 144h18v14h-18zM160 144h18v14h-18zM58 172h18v14H58zM92 172h18v14H92zM126 172h18v14h-18zM160 172h18v14h-18z\"/>"
        +"<path d=\"M462 144h18v14h-18zM496 144h18v14h-18zM530 144h18v14h-18zM564 144h18v14h-18zM462 172h18v14h-18zM496 172h18v14h-18zM530 172h18v14h-18zM564 172h18v14h-18z\"/>"
        // central hall: pediment, entablature, columns, door
        +"<path d=\"M190 199V112h260v87\"/><path d=\"M178 112h284M184 104h272M196 104l124-44 124 44\"/><circle cx=\"320\" cy=\"88\" r=\"9\"/>"
        +"<path d=\"M214 118v81M238 118v81M262 118v81M378 118v81M402 118v81M426 118v81\"/><path d=\"M298 199v-46a22 22 0 0 1 44 0v46\"/>"
        // flagpole
        +"<path d=\"M320 60V8\"/></g>"
        +"<path class=\"auth-campus__flag\" d=\"M320 9h38v24h-38z\"/><path class=\"auth-campus__star\" d=\"m339 14 1.9 4.6 4.9.3-3.8 3.1 1.2 4.8-4.2-2.7-4.2 2.7 1.2-4.8-3.8-3.1 4.9-.3z\"/>"
        +"</svg>";
    /// <summary>An optional real photo of the academy: put hoc-vien.jpg (or .jpeg/.png/.webp) in wwwroot/Picture and it appears behind the left panel.</summary>
    private static string? CampusPhoto(HttpContext context)
    {
        var env=context.RequestServices.GetService<IWebHostEnvironment>();
        if(env?.WebRootPath is not string root)return null;
        foreach(var name in new[]{"Anh_truong.jpg","Anh_truong2.jpg","hoc-vien.jpg","hoc-vien.jpeg","hoc-vien.png","hoc-vien.webp"})
            if(File.Exists(Path.Combine(root,"Picture",name)))return "/Picture/"+name;
        return null;
    }
    private static IResult ThanhAuthPage(HttpContext context,string title,string body,int status=200,bool staff=false,bool candidateLanding=false)
    {
        context.Response.Headers["Cache-Control"]="no-store";
        string? photo=CampusPhoto(context);
        string kind=staff?"staff-login":candidateLanding?"candidate-portal":"auth-standard";
        string cardClass=staff?"auth-card":"auth-card auth-card--wide";
        // Sign-in card: academy intro on the left, the form on the right, centred in the window.
        string html="<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><link rel=\"stylesheet\" href=\"/site.css?v=thanh-portal-3\"><link rel=\"stylesheet\" href=\"/staff-login.css?v=2\"><script>(function(){try{var t=localStorage.getItem('ts-theme-override')||(matchMedia('(prefers-color-scheme: dark)').matches?'dark':'light');document.documentElement.setAttribute('data-theme',t)}catch(e){}})()</script><meta name=\"theme-color\" content=\"#0b1222\"><title>"+title+" | Tuyển sinh mô phỏng</title></head><body class=\"auth-body thanh-auth "+kind+"\">"
            +"<main class=\"auth-shell\" id=\"main-content\">"
            +"<div class=\"auth-layout\"><aside class=\"auth-intro"+(photo is null?"":" auth-intro--photo")+"\""+(photo is null?"":" style=\"--campus:url('"+photo+"')\"")+">"
            +"<div class=\"auth-lockup\"><div class=\"auth-emblem\"><img src=\"/Picture/Logo_Aca.png\" alt=\"Logo Học viện Kỹ thuật và Công nghệ An ninh\" width=\"132\" height=\"132\"></div>"
            +"<div class=\"auth-lockup__text\"><strong>Học viện Kỹ thuật và Công nghệ An ninh</strong><small>Hệ thống tuyển sinh · bản mô phỏng học tập V12.0</small></div></div>"
            +"<div class=\"auth-intro__body\"><p class=\"auth-intro__title\">Quản lý hồ sơ dự tuyển</p><p>Nộp phiếu đăng ký, kiểm tra giấy tờ và theo dõi tiến độ hồ sơ ở cùng một nơi.</p>"
            +"<ul class=\"auth-features\"><li>"+Ui.Chip("key","amber")+"<span>Nộp phiếu và xác nhận bằng mã OTP</span></li><li>"+Ui.Chip("sparkles","teal")+"<span>Đọc học bạ từ ảnh và so với phiếu đăng ký</span></li><li>"+Ui.Chip("chart","rose")+"<span>Xếp hạng theo điểm xét tuyển và thống kê hồ sơ</span></li></ul></div>"
            +CampusArt+"</aside>"
            +"<div class=\"auth-stage\"><section class=\""+cardClass+"\"><div class=\"auth-card__badge\" aria-hidden=\"true\">"+Ui.IconSvg(candidateLanding?"user":"shield")+"</div><h1>"+title+"</h1>"+body+"</section></div></div>"
            +"<p class=\"auth-note\">Bản mô phỏng học tập, chỉ dùng dữ liệu giả. Không phải cổng tuyển sinh chính thức.</p></main>"
            +Ui.ThemeToggleHtml("theme-toggle--float")+"<script src=\"/password-toggle.js\"></script><script src=\"/theme-toggle.js\"></script></body></html>";
        return Results.Content(html,"text/html; charset=utf-8",statusCode:status);
    }
}
