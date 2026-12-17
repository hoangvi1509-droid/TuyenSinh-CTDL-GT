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
    // Total giữ cho thuật toán cũ; chỉ dùng nếu HasRankingScores.
    public decimal Total => Score1 + Score2 + Score3;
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
    public static readonly string[] Groups = ["Nhóm A", "Nhóm B", "Nhóm C"];
}
