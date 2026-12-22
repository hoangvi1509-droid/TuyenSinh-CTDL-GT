namespace TuyenSinh.SqlSandbox;

// Chỉ dùng cho kho SQL Server mô phỏng riêng; không phải mô hình đầy đủ của sản xuất.
public sealed class AdmissionPeriod
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public long NextSequence { get; set; } = 1;
    public byte[] RowVersion { get; set; } = [];
}
public sealed class Application
{
    public string PeriodCode { get; set; } = "";
    public string Code { get; set; } = "";
    public string State { get; set; } = "Pending";
    public int? CurrentRevision { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
public sealed class ApplicationVersion
{
    public string PeriodCode { get; set; } = "";
    public string Code { get; set; } = "";
    public int Revision { get; set; }
    public string Name { get; set; } = "";
    public string SampleGroup { get; set; } = "";
    public decimal Score1 { get; set; }
    public decimal Score2 { get; set; }
    public decimal Score3 { get; set; }
    public bool HasRankingScores { get; set; }
    public bool HasDocuments { get; set; }
    public bool HasDetailedForm { get; set; }
}
public sealed class AcademicYear
{
    public string PeriodCode { get; set; } = "";
    public string Code { get; set; } = "";
    public int Revision { get; set; }
    public int Grade { get; set; }
    public string DeclaredSchool { get; set; } = "";
    public string SchoolCode { get; set; } = "";
    public string Region { get; set; } = "";
    public string ProvinceCode { get; set; } = "";
    public string ReportingPeriod { get; set; } = "";
    public string Academic { get; set; } = "";
    public string Conduct { get; set; } = "";
    public string Term1Academic { get; set; } = "";
    public string Term1Conduct { get; set; } = "";
}
public sealed class Subject
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
public sealed class AcademicScore
{
    public string PeriodCode { get; set; } = "";
    public string Code { get; set; } = "";
    public int Revision { get; set; }
    public int Grade { get; set; }
    public int SubjectId { get; set; }
    public string Term { get; set; } = "";
    public decimal? Score { get; set; }
}
public sealed class QueueItem
{
    public string PeriodCode { get; set; } = "";
    public long Sequence { get; set; }
    public string Code { get; set; } = "";
    public int Revision { get; set; }
    public bool Active { get; set; } = true;
}
// Lịch sử nguồn được bảo toàn, không tạo ApplicationVersion giả cho revision cũ.
public sealed class LegacyReview
{
    public string PeriodCode { get; set; } = "";
    public long Sequence { get; set; }
    public string Code { get; set; } = "";
    public int OriginalRevision { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string Outcome { get; set; } = "";
    public string Note { get; set; } = "";
    public bool HasVersionSnapshot { get; set; }
}
public sealed class LegacyCheck
{
    public string PeriodCode { get; set; } = "";
    public long Sequence { get; set; }
    public int Ordinal { get; set; }
    public string Field { get; set; } = "";
    public string Declared { get; set; } = "";
    public string Evidence { get; set; } = "";
    public bool Matches { get; set; }
}
public sealed class LegacyAudit
{
    public string PeriodCode { get; set; } = "";
    public long Sequence { get; set; }
    public string Code { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public string Action { get; set; } = "";
}
public sealed class ImportBatch
{
    public string PeriodCode { get; set; } = "";
    public string SourceSha256 { get; set; } = "";
    public int ApplicationCount { get; set; }
    public int QueueCount { get; set; }
    public int ScoreCount { get; set; }
    public int ReviewCount { get; set; }
    public int AuditCount { get; set; }
}
