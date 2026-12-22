using Microsoft.EntityFrameworkCore;

namespace TuyenSinh.SqlSandbox;

public sealed partial class SandboxContext
{
    public DbSet<SqliteImportManifest> SqliteManifests=>Set<SqliteImportManifest>();
    public DbSet<ImportedAccess> ImportedAccessRows=>Set<ImportedAccess>();
    public DbSet<ImportedDraft> ImportedDrafts=>Set<ImportedDraft>();
    public DbSet<ImportedDocument> ImportedDocuments=>Set<ImportedDocument>();
    public DbSet<ImportedOcr> ImportedOcrRows=>Set<ImportedOcr>();
    public DbSet<ImportedActivity> ImportedActivities=>Set<ImportedActivity>();
    public DbSet<ImportedApplicantSnapshot> ImportedSnapshots=>Set<ImportedApplicantSnapshot>();
    private static void ConfigureSqliteImport(ModelBuilder b)
    {
        b.Entity<SqliteImportManifest>(e=>{
            e.ToTable("SqliteImportManifests");e.HasKey(x=>x.PeriodCode);
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.FileSha256).HasMaxLength(64);
            e.HasOne<ImportBatch>().WithMany().HasForeignKey(x=>x.PeriodCode).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<ImportedAccess>(e=>{
            e.ToTable("ImportedAccess");e.HasKey(x=>new{x.PeriodCode,x.Code});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.HasOne<SqliteImportManifest>().WithMany().HasForeignKey(x=>x.PeriodCode).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<ImportedDraft>(e=>{
            e.ToTable("ImportedDrafts");e.HasKey(x=>new{x.PeriodCode,x.Code});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.HasOne<ImportedAccess>().WithMany().HasForeignKey(x=>new{x.PeriodCode,x.Code}).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<ImportedDocument>(e=>{
            e.ToTable("ImportedDocuments");e.HasKey(x=>new{x.PeriodCode,x.SourceId});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.Property(x=>x.Kind).HasMaxLength(100);e.Property(x=>x.Name).HasMaxLength(180);
            e.Property(x=>x.Mime).HasMaxLength(64);e.Property(x=>x.Sha256).HasMaxLength(64);
            e.HasOne<Application>().WithMany().HasForeignKey(x=>new{x.PeriodCode,x.Code}).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x=>new{x.PeriodCode,x.Code,x.SourceId});
        });
        b.Entity<ImportedOcr>(e=>{
            e.ToTable("ImportedOcr");e.HasKey(x=>new{x.PeriodCode,x.DocumentId,x.Page});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);
            e.HasOne<ImportedDocument>().WithMany().HasForeignKey(x=>new{x.PeriodCode,SourceId=x.DocumentId}).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<ImportedActivity>(e=>{
            e.ToTable("ImportedActivities");e.HasKey(x=>new{x.PeriodCode,x.SourceId});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);e.Property(x=>x.Officer).HasMaxLength(64);
            e.HasOne<Application>().WithMany().HasForeignKey(x=>new{x.PeriodCode,x.Code}).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<ImportedApplicantSnapshot>(e=>{
            e.ToTable("ImportedApplicantSnapshots");e.HasKey(x=>new{x.PeriodCode,x.Code,x.Revision});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.HasOne<ApplicationVersion>().WithMany().HasForeignKey(x=>new{x.PeriodCode,x.Code,x.Revision}).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
