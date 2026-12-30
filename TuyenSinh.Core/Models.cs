namespace TuyenSinh.Core;

public enum FileStatus { Pending, NeedsCorrection, Verified, Archived }

/// <summary>Hồ sơ giả lập, chỉ chứa thông tin mẫu; không lưu CCCD, số điện thoại hoặc giấy tờ thật.</summary>
public sealed record Applicant(string Id, string Name, string Group, decimal Score1, decimal Score2,
    decimal Score3, bool HasDocuments, FileStatus Status = FileStatus.Pending,
    RegistrationDetails? Registration = null, ReviewDocuments? Evidence = null, DocumentCheck? Check = null)
{
    /// <summary>Phiên bản phiếu khai; bổ sung chứng từ không làm đổi phiên bản phiếu.</summary>
    public int Revision { get; init; } = 1;
    public bool HasRankingScores => Registration?.Form2026?.HasRankingScores ?? true;
    public decimal? RankingTotal => HasRankingScores ? Total : null;
    /// <summary>Tổng ba môn của tổ hợp (thang 30). Với phiếu 2026, Score1..3 là điểm trung bình 3 năm
    /// của ba môn tổ hợp, do AdmissionWorkspace tự tính từ phiếu, không lấy từ trình duyệt.</summary>
    public decimal SubjectTotal => Score1 + Score2 + Score3;
    /// <summary>Điểm ưu tiên khu vực + đối tượng, đã áp dụng mức giảm dần khi điểm 3 môn từ 22,5.</summary>
    public decimal PriorityBonus => AdmissionScoring.Bonus(SubjectTotal, Registration);
    /// <summary>Điểm xét tuyển = điểm 3 môn + điểm ưu tiên. Chỉ có nghĩa nếu HasRankingScores.</summary>
    public decimal Total => SubjectTotal + PriorityBonus;
}
public sealed record AuditEntry(long Sequence, DateTimeOffset Time, string Id, string Action);
public sealed record RankedApplicant(int Rank, Applicant Applicant, bool InSampleQuota);
public static class Labels
{
    public static string Status(FileStatus status) => status switch
    {
        FileStatus.Pending => "Chờ kiểm tra", FileStatus.NeedsCorrection => "Cần bổ sung",
        FileStatus.Verified => "Đã kiểm tra", FileStatus.Archived => "Đã lưu trữ", _ => "Không rõ"
    };
    /// <summary>Tổ hợp xét tuyển, cũng là nhóm xếp hạng của phiếu 2026.</summary>
    public static readonly string[] Groups = Array.ConvertAll(AdmissionScoring.Combinations, c => c.Code);
    /// <summary>Nhóm của hồ sơ mẫu V1.0 đã lưu trước đây; chỉ còn chấp nhận cho hồ sơ không có phiếu.</summary>
    public static readonly string[] LegacyGroups = ["Nhóm A", "Nhóm B", "Nhóm C"];
    /// <summary>Lựa chọn xếp hạng chung mọi tổ hợp (điểm cùng thang 30 nên so được với nhau).</summary>
    public const string AllGroups = "Tất cả tổ hợp";
}
