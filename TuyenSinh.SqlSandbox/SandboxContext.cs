using Microsoft.EntityFrameworkCore;

namespace TuyenSinh.SqlSandbox;

/// <summary>Mô hình quan hệ cho lát cắt đầu tiên. Không đăng ký vào TuyenSinh.Web.</summary>
public sealed partial class SandboxContext(DbContextOptions<SandboxContext> options) : DbContext(options)
{
    public DbSet<AdmissionPeriod> Periods => Set<AdmissionPeriod>();
    public DbSet<Application> Applications => Set<Application>();
    public DbSet<ApplicationVersion> Versions => Set<ApplicationVersion>();
    public DbSet<AcademicYear> Years => Set<AcademicYear>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<AcademicScore> Scores => Set<AcademicScore>();
    public DbSet<QueueItem> Queue => Set<QueueItem>();
    public DbSet<LegacyReview> Reviews => Set<LegacyReview>();
    public DbSet<LegacyCheck> Checks => Set<LegacyCheck>();
    public DbSet<LegacyAudit> Audit => Set<LegacyAudit>();
    public DbSet<ImportBatch> Batches => Set<ImportBatch>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        ConfigureSqliteImport(b);
        ConfigureWorkflow(b);
        ConfigureDetailed(b);
        b.Entity<AdmissionPeriod>(e =>
        {
            e.ToTable("AdmissionPeriods"); e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(32); e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        b.Entity<Application>(e =>
        {
            e.ToTable("Applications"); e.HasKey(x => new { x.PeriodCode,x.Code });
            e.Property(x => x.PeriodCode).HasMaxLength(32); e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.State).HasMaxLength(24); e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<AdmissionPeriod>().WithMany().HasForeignKey(x => x.PeriodCode).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<ApplicationVersion>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Code,Revision=x.CurrentRevision }).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<ApplicationVersion>(e =>
        {
            e.ToTable("ApplicationVersions"); e.HasKey(x => new { x.PeriodCode,x.Code,x.Revision });
            e.Property(x => x.PeriodCode).HasMaxLength(32); e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(200); e.Property(x => x.SampleGroup).HasMaxLength(32);
            e.Property(x => x.Score1).HasPrecision(18,8);e.Property(x => x.Score2).HasPrecision(18,8);e.Property(x => x.Score3).HasPrecision(18,8);
            e.HasOne<Application>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Code }).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<AcademicYear>(e =>
        {
            e.ToTable("AcademicYears"); e.HasKey(x => new { x.PeriodCode,x.Code,x.Revision,x.Grade });
            e.Property(x => x.PeriodCode).HasMaxLength(32);e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.DeclaredSchool).HasMaxLength(200);e.Property(x => x.SchoolCode).HasMaxLength(64);
            e.Property(x => x.Region).HasMaxLength(64);e.Property(x => x.ProvinceCode).HasMaxLength(64);
            e.Property(x => x.ReportingPeriod).HasMaxLength(32);
            e.Property(x => x.Academic).HasMaxLength(64);e.Property(x => x.Conduct).HasMaxLength(64);
            e.Property(x => x.Term1Academic).HasMaxLength(64);e.Property(x => x.Term1Conduct).HasMaxLength(64);
            e.HasOne<ApplicationVersion>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Code,x.Revision }).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<Subject>(e =>
        {
            e.ToTable("Subjects");e.HasKey(x => x.Id);e.Property(x => x.Id).ValueGeneratedNever();e.Property(x => x.Name).HasMaxLength(64);
            e.HasIndex(x => x.Name).IsUnique();
        });
        b.Entity<AcademicScore>(e =>
        {
            e.ToTable("AcademicScores");e.HasKey(x => new { x.PeriodCode,x.Code,x.Revision,x.Grade,x.SubjectId,x.Term });
            e.Property(x => x.PeriodCode).HasMaxLength(32);e.Property(x => x.Code).HasMaxLength(64);e.Property(x => x.Term).HasMaxLength(16);
            e.Property(x => x.Score).HasPrecision(18,8);
            e.HasOne<AcademicYear>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Code,x.Revision,x.Grade }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<QueueItem>(e =>
        {
            e.ToTable("ReviewQueue");e.HasKey(x => new { x.PeriodCode,x.Sequence });
            e.Property(x => x.PeriodCode).HasMaxLength(32);e.Property(x => x.Code).HasMaxLength(64);e.Property(x => x.Sequence).ValueGeneratedNever();
            e.HasOne<ApplicationVersion>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Code,x.Revision }).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => new { x.PeriodCode,x.Code }).IsUnique().HasFilter("[Active] = 1");
            e.HasIndex(x => new { x.PeriodCode,x.Active,x.Sequence });
        });
        b.Entity<LegacyReview>(e =>
        {
            e.ToTable("LegacyReviews");e.HasKey(x => new { x.PeriodCode,x.Sequence });
            e.Property(x => x.PeriodCode).HasMaxLength(32);e.Property(x => x.Code).HasMaxLength(64);
            e.Property(x => x.Outcome).HasMaxLength(24);e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<Application>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Code }).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<LegacyCheck>(e =>
        {
            e.ToTable("LegacyChecks");e.HasKey(x => new { x.PeriodCode,x.Sequence,x.Ordinal });
            e.Property(x => x.PeriodCode).HasMaxLength(32);
            e.HasOne<LegacyReview>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Sequence }).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<LegacyAudit>(e =>
        {
            e.ToTable("LegacyAudit");e.HasKey(x => new { x.PeriodCode,x.Sequence });
            e.Property(x => x.PeriodCode).HasMaxLength(32);e.Property(x => x.Code).HasMaxLength(64);
            e.HasOne<Application>().WithMany().HasForeignKey(x => new { x.PeriodCode,x.Code }).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<ImportBatch>(e =>
        {
            e.ToTable("ImportBatches");e.HasKey(x => x.PeriodCode);
            e.Property(x => x.PeriodCode).HasMaxLength(32);e.Property(x => x.SourceSha256).HasMaxLength(64);
            e.HasOne<AdmissionPeriod>().WithMany().HasForeignKey(x => x.PeriodCode).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
