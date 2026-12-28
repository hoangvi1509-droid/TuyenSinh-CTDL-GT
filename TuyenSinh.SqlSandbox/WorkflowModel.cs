using Microsoft.EntityFrameworkCore;

namespace TuyenSinh.SqlSandbox;

public sealed partial class SandboxContext
{
    internal DbSet<WorkflowLease> Leases => Set<WorkflowLease>();
    internal DbSet<WorkflowEvent> WorkflowEvents => Set<WorkflowEvent>();
    internal DbSet<WorkflowResult> WorkflowResults => Set<WorkflowResult>();

    private static void ConfigureWorkflow(ModelBuilder b)
    {
        b.Entity<WorkflowLease>(e =>
        {
            e.ToTable("WorkflowLeases"); e.HasKey(x=>x.PeriodCode);
            e.Property(x=>x.PeriodCode).HasMaxLength(32);
            e.Property(x=>x.Officer).HasMaxLength(64);
            e.Property(x=>x.SessionHash).HasMaxLength(64);
            e.Property(x=>x.TokenHash).HasMaxLength(64);
            e.Property(x=>x.ExpectedVersion).HasMaxLength(8);
            e.HasOne<QueueItem>().WithMany().HasForeignKey(x=>new {x.PeriodCode,x.Sequence}).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<WorkflowEvent>(e =>
        {
            e.ToTable("WorkflowEvents"); e.HasKey(x=>x.Id);
            e.Property(x=>x.PeriodCode).HasMaxLength(32);
            e.Property(x=>x.Officer).HasMaxLength(64);
            e.Property(x=>x.Action).HasMaxLength(24);
            e.HasOne<QueueItem>().WithMany().HasForeignKey(x=>new {x.PeriodCode,x.Sequence}).OnDelete(DeleteBehavior.NoAction);
        });
        b.Entity<WorkflowResult>(e =>
        {
            e.ToTable("WorkflowResults"); e.HasKey(x=>new {x.PeriodCode,x.Sequence});
            e.Property(x=>x.PeriodCode).HasMaxLength(32);
            e.Property(x=>x.Officer).HasMaxLength(64);
            e.Property(x=>x.Outcome).HasMaxLength(24);
            e.Property(x=>x.Note).HasMaxLength(500);
            e.HasOne<QueueItem>().WithMany().HasForeignKey(x=>new {x.PeriodCode,x.Sequence}).OnDelete(DeleteBehavior.NoAction);
        });
    }
}

internal sealed class WorkflowLease
{
    public string PeriodCode { get; set; } = "";
    public long Sequence { get; set; }
    public string Officer { get; set; } = "";
    public string SessionHash { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public DateTimeOffset Until { get; set; }
    public byte[] ExpectedVersion { get; set; } = [];
}
internal sealed class WorkflowEvent
{
    public long Id { get; set; }
    public string PeriodCode { get; set; } = "";
    public long Sequence { get; set; }
    public string Officer { get; set; } = "";
    public string Action { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
internal sealed class WorkflowResult
{
    public string PeriodCode { get; set; } = "";
    public long Sequence { get; set; }
    public string Officer { get; set; } = "";
    public string Outcome { get; set; } = "";
    public string Note { get; set; } = "";
    public string ItemsJson { get; set; } = "";
    public string? EvidenceJson { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
