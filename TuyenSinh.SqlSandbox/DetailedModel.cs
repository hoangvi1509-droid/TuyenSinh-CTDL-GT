using Microsoft.EntityFrameworkCore;

namespace TuyenSinh.SqlSandbox;

public sealed partial class SandboxContext
{
    internal DbSet<NativeForm> NativeForms=>Set<NativeForm>();
    internal DbSet<NativeDraft> NativeDrafts=>Set<NativeDraft>();
    internal DbSet<NativeDocument> NativeDocuments=>Set<NativeDocument>();
    internal DbSet<NativeOcr> NativeOcrRows=>Set<NativeOcr>();
    private static void ConfigureDetailed(ModelBuilder b)
    {
        b.Entity<NativeForm>(e=>{
            e.ToTable("NativeForms");e.HasKey(x=>new{x.PeriodCode,x.Code,x.Revision});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.HasOne<ApplicationVersion>().WithMany().HasForeignKey(x=>new{x.PeriodCode,x.Code,x.Revision}).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<NativeDraft>(e=>{
            e.ToTable("NativeDrafts");e.HasKey(x=>new{x.PeriodCode,x.Code});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.Property(x=>x.RowVersion).IsRowVersion();
            e.HasOne<AdmissionPeriod>().WithMany().HasForeignKey(x=>x.PeriodCode).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<NativeDocument>(e=>{
            e.ToTable("NativeDocuments");e.HasKey(x=>new{x.PeriodCode,x.Code,x.Revision,x.Id});
            e.Property(x=>x.Id).ValueGeneratedNever();
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.Property(x=>x.Kind).HasMaxLength(100);e.Property(x=>x.Name).HasMaxLength(180);
            e.Property(x=>x.Mime).HasMaxLength(64);e.Property(x=>x.Sha256).HasMaxLength(64);
            e.HasOne<NativeForm>().WithMany().HasForeignKey(x=>new{x.PeriodCode,x.Code,x.Revision}).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<NativeOcr>(e=>{
            e.ToTable("NativeOcr");e.HasKey(x=>new{x.PeriodCode,x.Code,x.Revision,x.Id,x.Page});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);e.Property(x=>x.Code).HasMaxLength(64);
            e.HasOne<NativeDocument>().WithMany().HasForeignKey(x=>new{x.PeriodCode,x.Code,x.Revision,x.Id}).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
internal sealed class NativeForm
{
    public string PeriodCode{get;set;}="";
    public string Code{get;set;}="";
    public int Revision{get;set;}
    public string Payload{get;set;}="";
}
internal sealed class NativeDraft
{
    public string PeriodCode{get;set;}="";
    public string Code{get;set;}="";
    public int BaseRevision{get;set;}
    public int Step{get;set;}
    public string Payload{get;set;}="";
    public DateTimeOffset Expires{get;set;}
    public byte[] RowVersion{get;set;}=[];
}
internal sealed class NativeDocument
{
    public string PeriodCode{get;set;}="";
    public string Code{get;set;}="";
    public int Revision{get;set;}
    public Guid Id{get;set;}
    public string Kind{get;set;}="";
    public string Name{get;set;}="";
    public string Mime{get;set;}="";
    public string Sha256{get;set;}="";
    public byte[] Content{get;set;}=[];
    public DateTimeOffset UploadedAt{get;set;}
}
internal sealed class NativeOcr
{
    public string PeriodCode{get;set;}="";
    public string Code{get;set;}="";
    public int Revision{get;set;}
    public Guid Id{get;set;}
    public int Page{get;set;}
    public string Text{get;set;}="";
    public string Tsv{get;set;}="";
    public DateTimeOffset ReadAt{get;set;}
}
