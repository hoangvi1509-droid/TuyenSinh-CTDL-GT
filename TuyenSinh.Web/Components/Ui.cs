using Microsoft.AspNetCore.Components;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Components;

/// <summary>Presentation helpers shared by the pages (CSS class names and icons only; no business logic).</summary>
public static class Ui
{
    /// <summary>Tag colour for a dossier status: blue pending, red needs correction, green verified, grey archived.</summary>
    public static string Tag(FileStatus status) => status switch
    {
        FileStatus.NeedsCorrection => "tag tag--red",
        FileStatus.Verified => "tag tag--green",
        FileStatus.Archived => "tag tag--grey",
        _ => "tag",
    };

    // Line icons, 24px grid, drawn with currentColor (outline style).
    private static readonly Dictionary<string, string> Paths = new()
    {
        ["dashboard"] = "<rect x=\"3\" y=\"3\" width=\"7\" height=\"9\" rx=\"1.5\"/><rect x=\"14\" y=\"3\" width=\"7\" height=\"5\" rx=\"1.5\"/><rect x=\"14\" y=\"12\" width=\"7\" height=\"9\" rx=\"1.5\"/><rect x=\"3\" y=\"16\" width=\"7\" height=\"5\" rx=\"1.5\"/>",
        ["file-plus"] = "<path d=\"M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z\"/><path d=\"M14 3v5h5M12 11v6M9 14h6\"/>",
        ["folder"] = "<path d=\"M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z\"/>",
        ["check"] = "<rect x=\"3\" y=\"3\" width=\"18\" height=\"18\" rx=\"3\"/><path d=\"m8 12 3 3 5-6\"/>",
        ["activity"] = "<path d=\"M3 12h4l3-8 4 16 3-8h4\"/>",
        ["trophy"] = "<path d=\"M8 21h8M12 17v4M7 4h10v5a5 5 0 0 1-10 0z\"/><path d=\"M17 5h3v2a3 3 0 0 1-3 3M7 5H4v2a3 3 0 0 0 3 3\"/>",
        ["chart"] = "<path d=\"M3 3v18h18\"/><path d=\"M8 17v-5M13 17V8M18 17v-9\"/>",
        ["history"] = "<path d=\"M3 12a9 9 0 1 0 3-6.7L3 8\"/><path d=\"M3 3v5h5M12 7v5l3 2\"/>",
        ["gauge"] = "<path d=\"m12 14 4-4\"/><path d=\"M3.3 19a10 10 0 1 1 17.4 0\"/>",
        ["users"] = "<path d=\"M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2\"/><circle cx=\"9\" cy=\"7\" r=\"4\"/><path d=\"M22 21v-2a4 4 0 0 0-3-3.9M16 3.1a4 4 0 0 1 0 7.8\"/>",
        ["menu"] = "<path d=\"M4 6h16M4 12h16M4 18h16\"/>",
        ["logout"] = "<path d=\"M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9\"/>",
        ["download"] = "<path d=\"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3\"/>",
        ["refresh"] = "<path d=\"M21 12a9 9 0 1 1-3-6.7L21 8\"/><path d=\"M21 3v5h-5\"/>",
        ["shield"] = "<path d=\"M12 3 4 6v6c0 4.5 3.4 8.3 8 9 4.6-.7 8-4.5 8-9V6z\"/><path d=\"m9 12 2 2 4-4\"/>",
        ["inbox"] = "<path d=\"M22 12h-6l-2 3h-4l-2-3H2\"/><path d=\"M5.5 5.1 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.5-6.9A2 2 0 0 0 16.8 4H7.2a2 2 0 0 0-1.7 1.1z\"/>",
        ["clock"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 7v5l3 2\"/>",
        ["badge-check"] = "<path d=\"M12 2.5 14.4 4l2.8-.2.9 2.7 2.3 1.6-.8 2.7.8 2.7-2.3 1.6-.9 2.7-2.8-.2L12 19.5 9.6 18l-2.8.2-.9-2.7L3.6 14l.8-2.7-.8-2.7 2.3-1.6.9-2.7 2.8.2z\"/><path d=\"m9 11 2 2 4-4\"/>",
        ["alert"] = "<path d=\"M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z\"/><path d=\"M12 9v4M12 17h.01\"/>",
        ["archive"] = "<rect x=\"2\" y=\"3\" width=\"20\" height=\"5\" rx=\"1\"/><path d=\"M4 8v11a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8M10 12h4\"/>",
        ["layers"] = "<path d=\"m12 2 10 5-10 5L2 7z\"/><path d=\"m2 17 10 5 10-5M2 12l10 5 10-5\"/>",
        ["calendar"] = "<rect x=\"3\" y=\"4\" width=\"18\" height=\"18\" rx=\"2\"/><path d=\"M16 2v4M8 2v4M3 10h18\"/>",
        ["search"] = "<circle cx=\"11\" cy=\"11\" r=\"7\"/><path d=\"m21 21-4.3-4.3\"/>",
        ["arrow-right"] = "<path d=\"M5 12h14M13 6l6 6-6 6\"/>",
        ["database"] = "<ellipse cx=\"12\" cy=\"5\" rx=\"8\" ry=\"3\"/><path d=\"M4 5v14c0 1.7 3.6 3 8 3s8-1.3 8-3V5\"/><path d=\"M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3\"/>",
        ["key"] = "<circle cx=\"7.5\" cy=\"15.5\" r=\"4.5\"/><path d=\"m10.7 12.3 9.8-9.8M17 6l3 3M15 8l2 2\"/>",
        ["user"] = "<circle cx=\"12\" cy=\"8\" r=\"4\"/><path d=\"M4 21v-1a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v1\"/>",
        ["user-plus"] = "<circle cx=\"9\" cy=\"8\" r=\"4\"/><path d=\"M2 21v-1a6 6 0 0 1 6-6h2a6 6 0 0 1 6 6v1M19 8v6M16 11h6\"/>",
        ["send"] = "<path d=\"M22 2 11 13\"/><path d=\"m22 2-7 20-4-9-9-4z\"/>",
        ["sparkles"] = "<path d=\"M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9z\"/><path d=\"M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z\"/>",
        ["graduation"] = "<path d=\"M22 9 12 4 2 9l10 5z\"/><path d=\"M6 11v5c0 1.7 2.7 3 6 3s6-1.3 6-3v-5M22 9v6\"/>",
        ["list"] = "<path d=\"M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01\"/>",
        ["phone"] = "<rect x=\"6\" y=\"2\" width=\"12\" height=\"20\" rx=\"2.5\"/><path d=\"M11 18h2\"/>",
        ["route"] = "<circle cx=\"6\" cy=\"19\" r=\"3\"/><circle cx=\"18\" cy=\"5\" r=\"3\"/><path d=\"M9 19h8.5a3.5 3.5 0 0 0 0-7h-11a3.5 3.5 0 0 1 0-7H15\"/>",
        ["book"] = "<path d=\"M4 19.5V5a2 2 0 0 1 2-2h14v16H6.5a2.5 2.5 0 0 0 0 5H20\"/><path d=\"M8 7h8M8 11h6\"/>",
    };

    /// <summary>Colour family of each workspace tab (sidebar chip, page banner). Purely decorative.</summary>
    public static string ToneOf(int tab) => tab switch
    {
        0 => "blue", 7 => "teal", 1 => "indigo", 2 => "green", 8 => "amber",
        3 => "gold", 4 => "sky", 5 => "rose", 10 => "red", _ => "blue",
    };

    /// <summary>Hairline square holding a one-colour line icon. The tone argument is kept for callers but no longer colours the tile.</summary>
    public static MarkupString Chip(string icon, string tone, string extraClass = "") =>
        new("<span class=\"chip" + (extraClass.Length > 0 ? " " + extraClass : "") + "\" aria-hidden=\"true\">" + IconSvg(icon) + "</span>");

    /// <summary>Greeting by time of day (server clock, local time).</summary>
    public static string Greeting()
    {
        int h = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Hour;
        return h < 11 ? "Chào buổi sáng" : h < 14 ? "Chào buổi trưa" : h < 18 ? "Chào buổi chiều" : "Chào buổi tối";
    }

    /// <summary>Today's date in Vietnamese, e.g. "Thứ Hai, 21/12/2026".</summary>
    public static string Today()
    {
        var d = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        string[] days = ["Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy"];
        return days[(int)d.DayOfWeek] + ", " + d.ToString("dd/MM/yyyy");
    }

    /// <summary>Decorative line drawing for console panels: an admission dossier moving through the three steps
    /// (submit form → check documents → ranking). Hidden from assistive technology.</summary>
    public const string HeroArtHtml =
        "<svg class=\"hero-art hero-art--v2\" viewBox=\"0 0 380 244\" fill=\"none\" aria-hidden=\"true\" focusable=\"false\">"
        + "<defs><radialGradient id=\"ha-halo\" cx=\"50%\" cy=\"50%\" r=\"50%\"><stop offset=\"0\" stop-color=\"#7fd8ff\" stop-opacity=\".35\"/><stop offset=\"1\" stop-color=\"#7fd8ff\" stop-opacity=\"0\"/></radialGradient>"
        + "<linearGradient id=\"ha-sheet\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" stop-color=\"#fff\" stop-opacity=\".22\"/><stop offset=\"1\" stop-color=\"#fff\" stop-opacity=\".08\"/></linearGradient></defs>"
        // soft light behind the dossier
        + "<ellipse cx=\"112\" cy=\"112\" rx=\"112\" ry=\"104\" fill=\"url(#ha-halo)\"/>"
        // dossier sheet: filled glass card with folded corner, photo, text lines
        + "<path class=\"sheet\" d=\"M40 18h114l28 28v158a6 6 0 0 1-6 6H46a6 6 0 0 1-6-6V24a6 6 0 0 1 6-6z\"/><path class=\"fold\" d=\"M154 18v22a6 6 0 0 0 6 6h22\"/>"
        + "<rect class=\"photo\" x=\"56\" y=\"38\" width=\"32\" height=\"40\" rx=\"5\"/><circle class=\"photo-head\" cx=\"72\" cy=\"53\" r=\"7\"/><path class=\"photo-head\" d=\"M61 74a11 9 0 0 1 22 0\"/>"
        + "<path class=\"line line--strong\" d=\"M100 46h50M100 59h38\"/><path class=\"line\" d=\"M100 72h44M56 98h110M56 113h92M56 128h102M56 143h76\"/>"
        // approval seal
        + "<circle class=\"seal\" cx=\"150\" cy=\"176\" r=\"18\"/><path class=\"seal-tick\" d=\"m142 176 6 6 10-11\"/>"
        // connectors: a faint rail with moving dashes on top
        + "<path class=\"rail\" d=\"M182 112h36M218 58v108M218 58h26M218 112h26M218 166h26\"/>"
        + "<path class=\"path\" d=\"M182 112h36M218 112V58h26M218 112h26M218 112v54h26\"/>"
        // three steps: two done, one waiting
        + "<circle class=\"step step--done\" cx=\"264\" cy=\"58\" r=\"20\"/><text class=\"step-num\" x=\"264\" y=\"58\">1</text>"
        + "<circle class=\"step step--done\" cx=\"264\" cy=\"112\" r=\"20\"/><text class=\"step-num\" x=\"264\" y=\"112\">2</text>"
        + "<circle class=\"step step--next\" cx=\"264\" cy=\"166\" r=\"20\"/><text class=\"step-num step-num--next\" x=\"264\" y=\"166\">3</text>"
        + "<text class=\"step-label\" x=\"294\" y=\"58\">Nộp phiếu</text><text class=\"step-label\" x=\"294\" y=\"112\">Kiểm tra</text><text class=\"step-label\" x=\"294\" y=\"166\">Xét tuyển</text>"
        + "<text class=\"caption\" x=\"40\" y=\"236\">Hồ sơ dự tuyển · 3 bước xử lý</text>"
        + "</svg>";

    public static MarkupString HeroArt => new(HeroArtHtml);

    /// <summary>Inline SVG icon (decorative: hidden from assistive technology).</summary>
    public static string IconSvg(string name) =>
        "<svg class=\"icon\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.75\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\" focusable=\"false\">"
        + (Paths.TryGetValue(name, out var p) ? p : "") + "</svg>";

    public static MarkupString Icon(string name) => new(IconSvg(name));

    /// <summary>Light/dark switch. theme-toggle.js handles clicks by delegation; both labels are in the markup and CSS shows the right one.</summary>
    public static string ThemeToggleHtml(string extraClass = "") =>
        "<button type=\"button\" class=\"theme-toggle " + extraClass + "\" title=\"Đổi giao diện sáng / tối\">"
        + "<svg class=\"icon icon-moon\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.75\" stroke-linecap=\"round\" aria-hidden=\"true\"><path d=\"M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z\"/></svg>"
        + "<svg class=\"icon icon-sun\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.75\" stroke-linecap=\"round\" aria-hidden=\"true\"><circle cx=\"12\" cy=\"12\" r=\"4\"/><path d=\"M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4\"/></svg>"
        + "<span class=\"theme-text theme-text--to-dark\">Giao diện tối</span><span class=\"theme-text theme-text--to-light\">Giao diện sáng</span></button>";

    public static MarkupString ThemeToggle(string extraClass = "") => new(ThemeToggleHtml(extraClass));

    /// <summary>First letter of a login name, for the avatar circle.</summary>
    public static string Initial(string? name) => string.IsNullOrWhiteSpace(name) ? "?" : name.Trim()[..1].ToUpperInvariant();
}
