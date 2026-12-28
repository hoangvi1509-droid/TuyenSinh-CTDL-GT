using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace TuyenSinh.SqlSandbox;

internal static class SqliteArchive
{
    private const string Period=FixtureImporter.PeriodCode;
    internal static string Sha(byte[] content)=>Convert.ToHexString(SHA256.HashData(content));
    private static void Require(bool passed,string item)
    {if(!passed)throw new InvalidOperationException("Đối chiếu lỗi: "+item);}

    // Caller owns the same transaction as normalized import. No independent commit.
    internal static async Task InsertAsync(SandboxContext db,SourceBundle source)
    {
        db.SqliteManifests.Add(new(){PeriodCode=Period,SourceVersion=source.Version,FileSha256=source.FileHash,
            AccessCount=source.Access.Count,DraftCount=source.Drafts.Count,DocumentCount=source.Documents.Count,
            OcrCount=source.Ocr.Count,ActivityCount=source.Activity.Count});
        foreach(var a in source.Access) db.ImportedAccessRows.Add(new(){PeriodCode=Period,Code=a.Code,Created=a.Created,Submitted=a.Submitted});
        foreach(var d in source.Drafts) db.ImportedDrafts.Add(new(){PeriodCode=Period,Code=d.Code,BaseRevision=d.BaseRevision,Saved=d.Saved,Expires=d.Expires,Payload=d.Payload});
        foreach(var d in source.Documents) db.ImportedDocuments.Add(new(){PeriodCode=Period,SourceId=d.Id,Code=d.Code,OriginalRevision=d.Revision,
            Kind=d.Kind,Name=d.Name,Mime=d.Mime,Uploaded=d.Uploaded,Content=d.Content,Sha256=Sha(d.Content),HasVersionSnapshot=d.HasVersion});
        foreach(var o in source.Ocr) db.ImportedOcrRows.Add(new(){PeriodCode=Period,DocumentId=o.DocumentId,Page=o.Page,Text=o.Text,Tsv=o.Tsv,ReadAt=o.Read});
        foreach(var a in source.Activity) db.ImportedActivities.Add(new(){PeriodCode=Period,SourceId=a.Id,Code=a.Code,OriginalRevision=a.Revision,
            Officer=a.Officer,Action=a.Action,OccurredAt=a.Time});
        foreach(var a in source.Workspace.All()) db.ImportedSnapshots.Add(new(){PeriodCode=Period,Code=a.Id,Revision=a.Revision,Payload=JsonSerializer.Serialize(a)});
        await db.SaveChangesAsync();
        await ReconcileAsync(db,source);
    }

    internal static async Task ReconcileAsync(SandboxContext db,SourceBundle source)
    {
        var manifest=await db.SqliteManifests.AsNoTracking().SingleAsync(x=>x.PeriodCode==Period);
        Require(manifest.SourceVersion==source.Version && manifest.FileSha256==source.FileHash &&
            manifest.AccessCount==source.Access.Count && manifest.DraftCount==source.Drafts.Count &&
            manifest.DocumentCount==source.Documents.Count && manifest.OcrCount==source.Ocr.Count &&
            manifest.ActivityCount==source.Activity.Count,"manifest SQLite");
        var access=await db.ImportedAccessRows.AsNoTracking().Where(x=>x.PeriodCode==Period).ToListAsync();
        Require(access.Count==source.Access.Count,"count access");
        foreach(var a in source.Access)
        {
            var x=access.Single(x=>x.Code==a.Code);
            Require(x.Created==a.Created && x.Submitted==a.Submitted,"access metadata");
            if(!a.Submitted)Require(!await db.Applications.AnyAsync(y=>y.PeriodCode==Period && y.Code==a.Code),"nháp không thành hồ sơ đã nộp");
        }
        var drafts=await db.ImportedDrafts.AsNoTracking().Where(x=>x.PeriodCode==Period).ToListAsync();
        Require(drafts.Count==source.Drafts.Count,"count draft");
        foreach(var d in source.Drafts)
        {
            var x=drafts.Single(x=>x.Code==d.Code);
            Require(x.BaseRevision==d.BaseRevision && x.Saved==d.Saved && x.Expires==d.Expires && x.Payload==d.Payload,"draft payload/times");
        }
        var docs=await db.ImportedDocuments.AsNoTracking().Where(x=>x.PeriodCode==Period).ToListAsync();
        Require(docs.Count==source.Documents.Count,"count documents");
        foreach(var d in source.Documents)
        {
            var x=docs.Single(x=>x.SourceId==d.Id);
            Require(x.Code==d.Code && x.OriginalRevision==d.Revision && x.Kind==d.Kind && x.Name==d.Name && x.Mime==d.Mime && x.Uploaded==d.Uploaded
                && x.HasVersionSnapshot==d.HasVersion && x.Sha256==Sha(d.Content) && x.Content.AsSpan().SequenceEqual(d.Content)
                && Sha(x.Content)==x.Sha256,"document BLOB/sha/revision");
            bool exists=await db.Versions.AnyAsync(v=>v.PeriodCode==Period && v.Code==d.Code && v.Revision==d.Revision);
            Require(exists==d.HasVersion,"không tạo version giả cho chứng từ cũ");
        }
        var ocr=await db.ImportedOcrRows.AsNoTracking().Where(x=>x.PeriodCode==Period).ToListAsync();
        Require(ocr.Count==source.Ocr.Count,"count OCR");
        foreach(var o in source.Ocr)
        {
            var x=ocr.Single(x=>x.DocumentId==o.DocumentId && x.Page==o.Page);
            Require(x.Text==o.Text && x.Tsv==o.Tsv && x.ReadAt==o.Read,"OCR đúng tệp/trang");
        }
        var activity=await db.ImportedActivities.AsNoTracking().Where(x=>x.PeriodCode==Period).ToListAsync();
        Require(activity.Count==source.Activity.Count,"count activity");
        foreach(var a in source.Activity)
        {
            var x=activity.Single(x=>x.SourceId==a.Id);
            Require(x.Code==a.Code && x.OriginalRevision==a.Revision && x.Officer==a.Officer && x.Action==a.Action && x.OccurredAt==a.Time,"nhật ký phân công");
        }
        var snapshots=await db.ImportedSnapshots.AsNoTracking().Where(x=>x.PeriodCode==Period).ToListAsync();
        var apps=source.Workspace.All();
        Require(snapshots.Count==apps.Count,"count snapshot toàn bộ khai báo");
        foreach(var a in apps)
        {
            var x=snapshots.Single(x=>x.Code==a.Id && x.Revision==a.Revision);
            Require(x.Payload==JsonSerializer.Serialize(a),"snapshot hiện hành đầy đủ");
        }
    }
}
