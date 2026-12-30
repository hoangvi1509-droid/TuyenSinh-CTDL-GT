using System.Globalization;
using System.Text;
namespace TuyenSinh.Core;

/// <summary>Cách tính điểm xét tuyển học bạ của bản mô phỏng.
/// <para>Điểm môn = trung bình điểm cả năm lớp 10, 11, 12 của môn đó (làm tròn 2 chữ số).
/// Điểm 3 môn = tổng ba môn thuộc tổ hợp thí sinh đã chọn (thang 30).
/// Điểm ưu tiên = khu vực + đối tượng; khi điểm 3 môn từ 22,5 trở lên thì giảm dần:
/// [(30 − điểm 3 môn) / 7,5] × mức ưu tiên (theo cách tính của quy chế tuyển sinh hiện hành).</para>
/// Mức điểm và danh sách tổ hợp chỉ để minh họa, không thay quy chế chính thức.</summary>
public static class AdmissionScoring
{
    public sealed record Combination(string Code, int[] Subjects)
    {
        public string SubjectNames => string.Join(", ", Array.ConvertAll(Subjects, i => Exam2026.Subjects[i]));
        public string Label => $"{Code} · {SubjectNames}";
    }
    // Chỉ số môn theo Exam2026.Subjects: 0 Toán, 1 Vật lí, 2 Hóa học, 3 Sinh học, 4 Ngữ văn, 5 Lịch sử, 6 Địa lí, 7 Ngoại ngữ.
    public static readonly Combination[] Combinations =
    [
        new("A00", [0, 1, 2]), new("A01", [0, 1, 7]), new("B00", [0, 2, 3]), new("C00", [4, 5, 6]), new("D01", [0, 4, 7])
    ];
    public static Combination? Find(string? code)
    {
        string key = (code ?? "").Trim().ToUpperInvariant();
        foreach (var c in Combinations) if (c.Code == key) return c;
        return null;
    }

    /// <summary>Khu vực ưu tiên hợp lệ và mức điểm cộng tương ứng.</summary>
    public static readonly (string Code, string Label, decimal Bonus)[] Regions =
    [
        ("1", "KV1 · +0,75", 0.75m), ("2NT", "KV2-NT · +0,5", 0.5m), ("2", "KV2 · +0,25", 0.25m), ("3", "KV3 · không cộng", 0m)
    ];
    private static string RegionKey(string? region)
    {
        string key = (region ?? "").Trim().ToUpperInvariant().Replace("KV", "").Replace("-", "").Replace(" ", "");
        return key;
    }
    public static bool IsRegion(string? region) { string k = RegionKey(region); foreach (var r in Regions) if (r.Code == k) return true; return false; }
    public static decimal RegionBonus(string? region) { string k = RegionKey(region); foreach (var r in Regions) if (r.Code == k) return r.Bonus; return 0; }

    /// <summary>Điểm cộng theo đối tượng ưu tiên. Gia đình liệt sĩ thuộc nhóm ưu tiên 1 (+2); diện A mẫu +2, diện B mẫu +1.</summary>
    public static decimal GroupBonus(string? priority) => priority switch
    {
        RegistrationRules.FamilyPriority => 2m,
        "Ưu tiên A (mẫu)" => 2m,
        "Ưu tiên B (mẫu)" => 1m,
        _ => 0m
    };

    /// <summary>Điểm từng môn của tổ hợp: trung bình cả năm ba lớp. Null nếu tổ hợp không hỗ trợ
    /// hoặc một năm chưa có điểm cả năm của môn đó (không coi thiếu điểm là 0).</summary>
    public static decimal?[] SubjectScores(Exam2026 form)
    {
        var result = new decimal?[3];
        var combination = Find(form.Combination);
        if (combination is null || form.Years is null || form.Years.Length != 3) return result;
        for (int k = 0; k < 3; k++)
        {
            int subject = combination.Subjects[k]; decimal sum = 0; bool complete = true;
            foreach (var year in form.Years)
            {
                if (year is null || year.Period != SchoolYear.FullYear || year.Marks is null || year.Marks.Length <= subject || year.Marks[subject] is not decimal m) { complete = false; break; }
                sum += m;
            }
            if (complete) result[k] = Math.Round(sum / 3m, 2, MidpointRounding.AwayFromZero);
        }
        return result;
    }
    public static bool HasAllScores(Exam2026 form) { foreach (var s in SubjectScores(form)) if (s is null) return false; return true; }

    /// <summary>Điểm ưu tiên sau khi áp dụng mức giảm dần cho thí sinh có điểm 3 môn từ 22,5.</summary>
    public static decimal Bonus(decimal subjectTotal, RegistrationDetails? details)
    {
        if (details is null) return 0;
        decimal raw = GroupBonus(details.Priority) + (details.Form2026 is Exam2026 f ? RegionBonus(f.PriorityRegion) : 0);
        if (raw <= 0) return 0;
        if (subjectTotal >= 22.5m) raw = Math.Max(0, (30m - subjectTotal) / 7.5m * raw);
        return Math.Round(raw, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Khóa tìm kiếm tên: bỏ dấu tiếng Việt, Đ→D, chữ hoa, gộp khoảng trắng. Người dùng gõ
    /// "nguyen" hoặc "Nguyễn" đều tìm được.</summary>
    public static string SearchKey(string? value)
    {
        var b = new StringBuilder();
        foreach (char c in (value ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            b.Append(c is 'đ' or 'Đ' ? 'D' : char.ToUpperInvariant(c));
        }
        return string.Join(" ", b.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
