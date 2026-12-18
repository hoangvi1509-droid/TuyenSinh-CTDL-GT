using Microsoft.EntityFrameworkCore;

namespace TuyenSinh.SqlSandbox;

public sealed record ApplicantSummary(string Code,int Revision,string Name,string State,bool HasRankingScores);
public sealed record QueueSummary(long Position,string Code,int Revision);
public sealed record DocumentSummary(long Id,string Code,int OriginalRevision,string Name,string Mime,string Sha256,byte[] Content);

/// <summary>Read-only projection in the SQL sandbox. The period is supplied by the trusted caller.
/// This is NOT an authorization service and must not be injected into Web before policy integration.</summary>
public sealed class SqlAdmissionRepository(SandboxContext db,string periodCode)
{
    public Task<ApplicantSummary?> FindAsync(string code)=>
        (from app in db.Applications.AsNoTracking()
         join rev in db.Versions.AsNoTracking()
             on new { app.PeriodCode,app.Code,Revision=app.CurrentRevision }
             equals new { rev.PeriodCode,rev.Code,Revision=(int?)rev.Revision }
         where app.PeriodCode==periodCode && app.Code==code
         select new ApplicantSummary(app.Code,rev.Revision,rev.Name,app.State,rev.HasRankingScores)).SingleOrDefaultAsync();

    public Task<List<ApplicantSummary>> ListAsync(int skip,int take)
    {
        if(skip<0 || take is <1 or >100)throw new ArgumentOutOfRangeException(nameof(take));
        var query=from app in db.Applications.AsNoTracking()
                  join rev in db.Versions.AsNoTracking()
                    on new { app.PeriodCode,app.Code,Revision=app.CurrentRevision }
                    equals new { rev.PeriodCode,rev.Code,Revision=(int?)rev.Revision }
                  where app.PeriodCode==periodCode
                  orderby app.Code
                  select new {app.Code,rev.Revision,rev.Name,app.State,rev.HasRankingScores};
        return query.Skip(skip).Take(take).Select(x=>new ApplicantSummary(x.Code,x.Revision,x.Name,x.State,x.HasRankingScores)).ToListAsync();
    }
    public Task<List<QueueSummary>> PendingAsync()=>db.Queue.AsNoTracking()
        .Where(x=>x.PeriodCode==periodCode && x.Active).OrderBy(x=>x.Sequence)
        .Select(x=>new QueueSummary(x.Sequence,x.Code,x.Revision)).ToListAsync();
    public Task<DocumentSummary?> GetDocumentAsync(string code,long documentId)=>db.ImportedDocuments.AsNoTracking()
        .Where(x=>x.PeriodCode==periodCode && x.Code==code && x.SourceId==documentId)
        .Select(x=>new DocumentSummary(x.SourceId,x.Code,x.OriginalRevision,x.Name,x.Mime,x.Sha256,x.Content)).SingleOrDefaultAsync();
}
