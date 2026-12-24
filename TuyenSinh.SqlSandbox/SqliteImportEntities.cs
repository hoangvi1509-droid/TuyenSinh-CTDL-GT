namespace TuyenSinh.SqlSandbox;

// Staging archive only: these tables cannot grant access or resume a session.
public sealed class SqliteImportManifest
{
    public string PeriodCode {get;set;}="";
    public long SourceVersion {get;set;}
    public string FileSha256 {get;set;}="";
    public int AccessCount {get;set;}
    public int DraftCount {get;set;}
    public int DocumentCount {get;set;}
    public int OcrCount {get;set;}
    public int ActivityCount {get;set;}
}
public sealed class ImportedAccess
{
    public string PeriodCode {get;set;}="";
    public string Code {get;set;}="";
    public DateTimeOffset Created {get;set;}
    public bool Submitted {get;set;}
}
public sealed class ImportedDraft
{
    public string PeriodCode {get;set;}="";
    public string Code {get;set;}="";
    public int BaseRevision {get;set;}
    public DateTimeOffset Saved {get;set;}
    public DateTimeOffset Expires {get;set;}
    public string Payload {get;set;}="";
}
public sealed class ImportedDocument
{
    public string PeriodCode {get;set;}="";
    public long SourceId {get;set;}
    public string Code {get;set;}="";
    public int OriginalRevision {get;set;}
    public string Kind {get;set;}="";
    public string Name {get;set;}="";
    public string Mime {get;set;}="";
    public DateTimeOffset Uploaded {get;set;}
    public byte[] Content {get;set;}=[];
    public string Sha256 {get;set;}="";
    public bool HasVersionSnapshot {get;set;}
}
public sealed class ImportedOcr
{
    public string PeriodCode {get;set;}="";
    public long DocumentId {get;set;}
    public int Page {get;set;}
    public string Text {get;set;}="";
    public string Tsv {get;set;}="";
    public DateTimeOffset ReadAt {get;set;}
}
public sealed class ImportedActivity
{
    public string PeriodCode {get;set;}="";
    public long SourceId {get;set;}
    public string Code {get;set;}="";
    public int OriginalRevision {get;set;}
    public string Officer {get;set;}="";
    public string Action {get;set;}="";
    public DateTimeOffset OccurredAt {get;set;}
}
public sealed class ImportedApplicantSnapshot
{
    public string PeriodCode {get;set;}="";
    public string Code {get;set;}="";
    public int Revision {get;set;}
    // Full synthetic source archive, not the normalized write model.
    public string Payload {get;set;}="";
}
