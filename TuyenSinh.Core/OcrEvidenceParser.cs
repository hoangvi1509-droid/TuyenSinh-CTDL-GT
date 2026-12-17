using System.Globalization;
using System.Text.RegularExpressions;

namespace TuyenSinh.Core;

public sealed record OcrSuggestion(string Key, string Label, string Value);

/// <summary>Trích xuất bảo thủ từ văn bản OCR. Không xác thực giấy tờ, không suy diễn ô thiếu.</summary>
public static class OcrEvidenceParser
{
    public static List<OcrSuggestion> Extract(string text, string mode)
    {
        var candidates = new List<OcrSuggestion>();
        var conflicts = new List<string>();
        void Add(string key, string label, string value)
        {
            value = value.Trim();
            if (value.Length == 0 || conflicts.Contains(key)) return;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Key != key) continue;
                if (candidates[i].Value == value) return;
                candidates.RemoveAt(i); conflicts.Add(key); return;
            }
            candidates.Add(new(key, label, value));
        }
        foreach (string original in text.Replace("\r", "").Split('\n'))
        {
            string line = original.Trim();
            if (mode == "year" && line.TrimStart('|').Split('|').Length >= 4)
            {
                // Dòng có ranh giới ô rõ ràng: tên | HK I | HK II | cả năm [| đánh giá lại | nhận xét].
                // Ô rỗng giữ nguyên vị trí; không dịch các điểm sang cột khác.
                var cells = line.TrimStart('|').Split('|');
                if (cells.Length is >= 4 and <= 6)
                {
                    string name = cells[0].Trim();
                    for (int i=0;i<Exam2026.Subjects.Length;i++)
                    {
                        string subject = Exam2026.Subjects[i];
                        if (!string.Equals(name,subject,StringComparison.OrdinalIgnoreCase) && !(i==7 && (name=="Ngoại ngữ 1 (Tiếng Anh)" || name=="Tiếng Anh"))) continue;
                        string[] keys=["t1","t2","full"]; string[] labels=["HK I","HK II","Cả năm"];
                        for(int j=0;j<3;j++) if(decimal.TryParse(cells[j+1].Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var v)&&v is >=0 and <=10) Add($"{keys[j]}-{i}",subject+" / "+labels[j],v.ToString(CultureInfo.InvariantCulture));
                    }
                }
                continue;
            }
            if (mode == "cover")
            {
                Label("name", "Họ và tên", @"Họ\s*(?:và\s*)?tên");
                Date("birth", "Ngày sinh", @"Ngày\s*sinh");
                Label("sex", "Giới tính", @"Giới\s*tính");
                Label("birthplace", "Nơi sinh", @"Nơi\s*sinh");
                Label("ethnicity", "Dân tộc", @"Dân\s*tộc");
            }
            else if (mode == "family" || mode == "merit")
            {
                Label("martyr", "Người được ghi công", @"(?:Chứng\s*nhận\s+)?Liệt\s*sĩ");
                Label("reference", "Số bằng", @"Số\s*bằng");
            }
            else if (mode == "ielts")
            {
                Label("family", "Family Name", "Family Name");
                Label("given", "First Name(s)", @"First Name(?:\(s\))?");
                Label("id", "Candidate ID", "Candidate ID");
                Label("trf", "Test Report Form Number", "Test Report Form Number");
                Date("birth", "Date of Birth", "Date of Birth");
                var match = Regex.Match(line, @"^Overall(?: Band Score)?\s*[:|]?\s*([0-9](?:[.,][05])?)$", RegexOptions.IgnoreCase);
                if (match.Success && decimal.TryParse(match.Groups[1].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var band) && band <= 9)
                    Add("band", "Overall Band", band.ToString(CultureInfo.InvariantCulture));
            }
            else if (mode is "year" or "term1")
            {
                for (int i = 0; i < Exam2026.Subjects.Length; i++)
                {
                    string subject = Exam2026.Subjects[i];
                    string pattern = i switch { 1 => @"Vật\s+l[íý]", 6 => @"Địa\s+l[íý]", 7 => @"(?:Ngoại ngữ(?: 1)?(?:\s*\(?Tiếng Anh\)?)?|Tiếng Anh)", _ => Regex.Escape(subject) };
                    string number = @"(\d{1,2}(?:[.,]\d)?)";
                    // Chỉ nhận dòng rõ ràng: tên môn + đúng 3 cột hoặc đúng 1 cột HK I do người dùng chuẩn hóa.
                    string suffix = mode == "year" ? $@"{number}\s+{number}\s+{number}" : number;
                    var m = Regex.Match(line, $@"^{pattern}\s*[:|]?\s*{suffix}$", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    var values = new decimal[mode == "year" ? 3 : 1]; bool ok = true;
                    for (int j = 0; j < values.Length; j++)
                        if (!decimal.TryParse(m.Groups[j + 1].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out values[j]) || values[j] < 0 || values[j] > 10) ok = false;
                    if (!ok) continue;
                    Add($"t1-{i}", subject + " / HK I", values[0].ToString(CultureInfo.InvariantCulture));
                    if (mode == "year") { Add($"t2-{i}", subject + " / HK II", values[1].ToString(CultureInfo.InvariantCulture)); Add($"full-{i}", subject + " / Cả năm", values[2].ToString(CultureInfo.InvariantCulture)); }
                }
            }
            void Label(string key, string label, string regex)
            {
                var m = Regex.Match(line, $@"^{regex}\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                if (m.Success) Add(key, label, m.Groups[1].Value);
            }
            void Date(string key, string label, string regex)
            {
                var m = Regex.Match(line, $@"^{regex}\s*[:|]?\s*(.+)$", RegexOptions.IgnoreCase);
                if (m.Success && DateTime.TryParseExact(m.Groups[1].Value.Trim(), ["d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "d/MMM/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    Add(key, label, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
        }
        return candidates;
    }
}
