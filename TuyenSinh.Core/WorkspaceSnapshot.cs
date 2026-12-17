namespace TuyenSinh.Core;

/// <summary>Bản chụp dữ liệu nghiệp vụ; không chứa mật khẩu, OTP hoặc cấu trúc nút nội bộ.</summary>
public sealed record WorkspaceSnapshot(int SchemaVersion, List<Applicant> Applicants,
    string[] Pending, List<AuditEntry> Audit, List<ReviewRound> ReviewRounds);
