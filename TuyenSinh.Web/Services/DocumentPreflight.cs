using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TuyenSinh.Web.Services;

/// <summary>Only numeric measurements leave the browser during the canvas check.</summary>
public sealed record PhotoMetrics(int Width,int Height,double Light,double Contrast,double Sharpness);
public sealed record ScanPreview(int? PageCount,string[] Pages);
public sealed record PreflightResult(string? Kind,string Reason,string[] Notes);

/// <summary>Advisory checks only. No identity, eligibility or authenticity judgement.</summary>
public static class DocumentPreflight
{
    private static readonly Regex PageLabel=new(@"\b(?:trang|page)\s*[:.]?\s*(\d{1,3})\s*(?:/|tren|of)\s*(\d{1,3})\b",
        RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    private static readonly Regex Grade=new(@"\blop\s*:?\s*(10|11|12)\b",RegexOptions.NonBacktracking);

    public static string[] Quality(PhotoMetrics m)
    {
        var notes=new List<string>();
        if(m.Width<=0 || m.Height<=0 || !double.IsFinite(m.Light) || !double.IsFinite(m.Contrast) || !double.IsFinite(m.Sharpness))
            return ["Chưa đo được chất lượng ảnh. Kiểm tra ảnh gốc."];
        if(Math.Min(m.Width,m.Height)<650)
            notes.Add("Ảnh nhỏ. Chụp gần hơn nhưng vẫn giữ đủ bốn góc trang.");
        if(m.Light<60)notes.Add("Ảnh tối. Tăng ánh sáng và tránh bóng đổ trên trang.");
        if(m.Contrast<13)
            notes.Add(m.Light>235?"Ảnh gần như trắng. Kiểm tra lóa sáng hoặc trang trống.":"Độ tương phản thấp. Kiểm tra chữ có bị chìm vào nền.");
        else if(m.Sharpness<42)
            notes.Add("Ảnh có thể bị mờ. Lau ống kính, lấy nét vào chữ và giữ máy đứng yên.");
        return notes.ToArray();
    }

    private static string Normalize(string value)
    {
        var result=new StringBuilder();
        foreach(char c in value.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)result.Append(c=='đ'?'d':c);
        return string.Join(" ",result.ToString().Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
    }

    public static PreflightResult Inspect(ScanPreview input)
    {
        var notes=new List<string>();
        var matches=new Dictionary<string,string>();
        var printed=new List<(int Page,int Total)>();
        int labelledPages=0;
        for(int i=0;i<input.Pages.Length;i++)
        {
            string text=Normalize(input.Pages[i]);
            if(text.Length==0){notes.Add($"Trang {i+1} chưa đọc được chữ. Kiểm tra ảnh mờ hoặc trang trống.");continue;}
            var markers=PageLabel.Matches(text);
            if(markers.Count>0)labelledPages++;
            foreach(Match m in markers)
                if(int.TryParse(m.Groups[1].Value,out int page)&&int.TryParse(m.Groups[2].Value,out int total)&&page>0&&total>0)
                    printed.Add((page,total));
            if(text.Contains("ielts") && (text.Contains("test report form") || text.Contains("overall band") || text.Contains("band score")))
                matches["IELTS"]="Có chữ IELTS và tiêu đề phiếu điểm hoặc điểm tổng.";
            if(text.Contains("danh sach than nhan"))
                matches["Danh sách thân nhân"]="Đọc được tiêu đề danh sách thân nhân.";
            if(text.Contains("to quoc ghi cong"))
                matches["Bằng Tổ quốc ghi công"]="Đọc được cụm Tổ quốc ghi công.";
            if(text.Contains("chung nhan") && text.Contains("gia dinh liet si"))
                matches["Chứng nhận gia đình liệt sĩ"]="Có tiêu đề chứng nhận và cụm gia đình liệt sĩ.";
            if(text.Contains("hoc ba") && (text.Contains("bia hoc ba") || (text.Contains("ngay sinh") && text.Contains("ho va ten") && !text.Contains("ca nam"))))
                matches["Bìa học bạ"]="Có tiêu đề học bạ và thông tin trên bìa.";
            if(text.Contains("hoc ba") || (text.Contains("ca nam") && text.Contains("hoc ky")))
                foreach(Match m in Grade.Matches(text))
                {
                    string number=m.Groups[1].Value;
                    matches["Học bạ lớp "+number]="Có tiêu đề học bạ hoặc bảng điểm và dòng lớp "+number+".";
                }
        }
        if(input.PageCount is int n && n>input.Pages.Length)
            notes.Add($"Chỉ đọc {input.Pages.Length} trang đầu trong {n} trang. Hãy mở bản gốc để kiểm tra phần còn lại.");
        if(printed.Count>0)
        {
            int expected=printed[0].Total;
            if(printed.Any(p=>p.Total!=expected || p.Page>p.Total) || labelledPages!=printed.Count)
                notes.Add("Số trang in trên tài liệu không nhất quán. Kiểm tra từng trang gốc.");
            else
            {
                if(input.PageCount is int count && count<expected)
                    notes.Add($"Có thể thiếu trang. Tệp có {count} trang, tài liệu ghi {expected} trang. Kiểm tra các tệp bổ sung.");
                if(printed.Select(p=>p.Page).Distinct().Count()<printed.Count)
                    notes.Add("Có số trang lặp. Kiểm tra xem đã chụp trùng trang chưa.");
                if(expected<=30 && input.PageCount==input.Pages.Length && labelledPages==input.Pages.Length)
                {
                    var absent=Enumerable.Range(1,expected).Except(printed.Select(p=>p.Page)).ToArray();
                    if(absent.Length>0)notes.Add("Không thấy số trang "+string.Join(", ",absent)+" trong tệp này.");
                    if(!printed.Select(p=>p.Page).SequenceEqual(printed.Select(p=>p.Page).Order()))
                        notes.Add("Thứ tự các trang có thể bị đảo. Hãy xem lại bản gốc.");
                }
            }
        }
        else notes.Add("Không đọc được số trang dạng 1/3. Hãy tự kiểm tra đủ trang.");
        if(matches.Count!=1)
            return new(null,matches.Count==0?"Chưa đủ dấu hiệu nhận ra loại giấy tờ.":"Có dấu hiệu của nhiều loại giấy tờ. Kiểm tra lại hoặc tách tệp.",notes.ToArray());
        var match=matches.Single();
        return new(match.Key,match.Value,notes.ToArray());
    }
}
