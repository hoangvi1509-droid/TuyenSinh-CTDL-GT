using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace TuyenSinh.Core;

// Các trường minh họa; không phải mẫu phiếu hoặc quy chế chính thức của Học viện.
public sealed record RegistrationDetails(string BirthDate, string School, string Phone, string Priority, Exam2026? Form2026 = null);
public sealed record Transcript(string ApplicantId, string Name, string BirthDate, string School,
    decimal Score1, decimal Score2, decimal Score3);
public sealed record PriorityCertificate(string ApplicantId, string Name, string BirthDate, string Category, string Number);
public sealed record ReviewDocuments(Transcript? Transcript, PriorityCertificate? Certificate, ExtendedEvidence? Extended = null);
public sealed record CheckItem(string Field, string Declared, string Evidence, bool Matches)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string? FieldId=>ReviewFields.Resolve(Field)?.Id;
    [System.Text.Json.Serialization.JsonIgnore]
    public string Caption=>ReviewFields.Resolve(Field)?.Caption??Field;
}
public sealed record DocumentCheck(CheckItem[] Items)
{
    public bool Passed { get { foreach (var item in Items) if (!item.Matches) return false; return Items.Length > 0; } }
}
public static class RegistrationRules
{
    public const string NoPriority = "Không ưu tiên";
    public const string FamilyPriority = "Gia đình liệt sĩ (mẫu)";
    public static readonly string[] Priorities = [NoPriority, "Ưu tiên A (mẫu)", "Ưu tiên B (mẫu)", FamilyPriority];
    public static bool IsDemoPhone(string phone) => phone is "0900000001" or "0900000002" or "0900000003";
    public static void Validate(RegistrationDetails d)
    {
        if (!DateOnly.TryParseExact(d.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var birth)
            || birth < new DateOnly(1900,1,1) || birth > DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentException("Ngày sinh mẫu phải hợp lệ (yyyy-MM-dd).");
        if (string.IsNullOrWhiteSpace(d.School) || d.School.Trim().Length > 100) throw new ArgumentException("Nhập tên trường mẫu (1–100 ký tự).");
        if (!IsDemoPhone(d.Phone)) throw new ArgumentException("Chỉ chọn số điện thoại mô phỏng.");
        d.Form2026?.Validate();
        foreach (var p in Priorities) if (p == d.Priority) return;
        throw new ArgumentException("Diện ưu tiên mẫu không hợp lệ.");
    }
    /// <summary>Kiểm tra thêm cho phiếu nộp mới: tổ hợp và khu vực ưu tiên phải thuộc danh sách tính điểm được.
    /// Không áp dụng khi nạp kho cũ, để dữ liệu đã lưu trước đây vẫn mở được.</summary>
    public static void ValidateNew(RegistrationDetails d)
    {
        Validate(d);
        if (d.Form2026 is not Exam2026 f) return;
        if (AdmissionScoring.Find(f.Combination) is null)
            throw new ArgumentException("Chọn tổ hợp xét tuyển trong danh sách: " + string.Join(", ", Labels.Groups) + ".");
        if (!AdmissionScoring.IsRegion(f.PriorityRegion))
            throw new ArgumentException("Chọn khu vực ưu tiên: KV1, KV2-NT, KV2 hoặc KV3.");
    }
}
public static class DocumentVerifier
{
    private static string Normalize(string s) => string.Join(" ", (s??"").Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    public static DocumentCheck Compare(Applicant a, ReviewDocuments evidence)
    {
        var d = a.Registration ?? throw new InvalidOperationException("Hồ sơ cũ không có phiếu chi tiết.");
        if (d.Form2026 is not null) return ExamDocumentVerifier.Compare(a,evidence);
        var items = new List<CheckItem>();
        void Text(string field, string expected, string actual) => items.Add(new(field, expected, actual, !string.IsNullOrWhiteSpace(expected) && Normalize(expected) == Normalize(actual)));
        void Score(string field, decimal expected, decimal actual) => items.Add(new(field, expected.ToString("0.##"), actual.ToString("0.##"), actual >= 0 && actual <= 10 && expected == actual));
        if (evidence.Transcript is Transcript t)
        {
            Text(ReviewFields.StorageName("cover.id"), a.Id, t.ApplicantId);
            Text(ReviewFields.StorageName("cover.name"), a.Name, t.Name);
            Text(ReviewFields.StorageName("cover.birth"), d.BirthDate, t.BirthDate);
            Text(ReviewFields.StorageName("record.school"), d.School, t.School);
            Score(ReviewFields.StorageName("record.score1"), a.Score1, t.Score1);
            Score(ReviewFields.StorageName("record.score2"), a.Score2, t.Score2);
            Score(ReviewFields.StorageName("record.score3"), a.Score3, t.Score3);
        }
        else items.Add(new(ReviewFields.StorageName("record.required"), "Bắt buộc", "Thiếu", false));
        if (d.Priority != RegistrationRules.NoPriority)
        {
            if (evidence.Certificate is PriorityCertificate c)
            {
                Text(ReviewFields.StorageName("priority.id"), a.Id, c.ApplicantId);
                Text(ReviewFields.StorageName("priority.name"), a.Name, c.Name);
                Text(ReviewFields.StorageName("priority.birth"), d.BirthDate, c.BirthDate);
                Text(ReviewFields.StorageName("priority.category"), d.Priority, c.Category);
                items.Add(new(ReviewFields.StorageName("priority.number"), "Không bỏ trống", c.Number, !string.IsNullOrWhiteSpace(c.Number) && c.Number.Length <= 50));
            }
            else items.Add(new(ReviewFields.StorageName("priority.required"), "Bắt buộc khi khai ưu tiên", "Thiếu", false));
        }
        else if (evidence.Certificate is not null)
            items.Add(new(ReviewFields.StorageName("priority.required"), "Không khai ưu tiên", "Có chứng nhận; cần làm rõ", false));
        return new(items.ToArray());
    }
}

/// <summary>Hai bước xác thực trong phiên demo: mật khẩu tài khoản mẫu và OTP vào hộp thư SMS giả lập.
/// Không cung cấp bảo mật đăng nhập thực tế. Không ghi OTP/mật khẩu vào hồ sơ hoặc nhật ký.</summary>
public sealed class DemoPhoneVerification
{
    private readonly TimeProvider clock;
    private string? code, boundId, boundPhone;
    private DateTimeOffset expires, resendAfter;
    private int attempts;
    private bool verified;
    public DemoPhoneVerification(TimeProvider? clock = null) { this.clock = clock ?? TimeProvider.System; }
    /// <summary>Bản cũ: kiểm mật khẩu demo cố định. Giữ để tương thích kiểm thử.</summary>
    public string Issue(string password, string id, string phone)
    {
        if (clock.GetUtcNow() < resendAfter) throw new InvalidOperationException("Chờ 30 giây trước khi yêu cầu mã mới.");
        if (password != "Demo@12345") throw new InvalidOperationException("Sai mật khẩu tài khoản mẫu.");
        return Issue(id, phone);
    }
    /// <summary>Gửi OTP khi bên gọi đã xác thực mật khẩu của chính người đang đăng nhập (bước 1).</summary>
    public string Issue(string id, string phone)
    {
        var now = clock.GetUtcNow();
        if (now < resendAfter) throw new InvalidOperationException("Chờ 30 giây trước khi yêu cầu mã mới.");
        if (!RegistrationRules.IsDemoPhone(phone) || string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Chọn số mẫu và nhập mã hồ sơ trước.");
        boundId = AdmissionWorkspace.NormalizeId(id); boundPhone = phone;
        code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        expires = now.AddMinutes(3); resendAfter = now.AddSeconds(30); attempts = 0; verified = false;
        return code;
    }
    public bool Confirm(string input, string id, string phone)
    {
        if (code is null || clock.GetUtcNow() >= expires || attempts >= 5 || !Matches(id,phone)) return false;
        attempts++;
        if (!string.Equals(input, code, StringComparison.Ordinal)) { if (attempts >= 5) code = null; return false; }
        code = null; verified = true; return true;
    }
    private bool Matches(string id,string phone) => boundId == AdmissionWorkspace.NormalizeId(id) && boundPhone == phone;
    public bool IsVerified(string id,string phone) => verified && clock.GetUtcNow() < expires && Matches(id,phone);
    public void Consume(string id,string phone)
    {
        if (!IsVerified(id,phone)) throw new InvalidOperationException("Cần xác thực hai bước cho đúng mã hồ sơ và số điện thoại mẫu.");
        verified = false; code = null;
    }
}
