using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TuyenSinh.SqlSandbox.Migrations;

[DbContext(typeof(SandboxContext))]
[Migration("20261218000200_SqliteSourceArchive")]
public sealed class SqliteSourceArchive : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE dbo.SqliteImportManifests(
                PeriodCode nvarchar(32) NOT NULL PRIMARY KEY, SourceVersion bigint NOT NULL CHECK(SourceVersion>=1),
                FileSha256 nvarchar(64) NOT NULL CHECK(LEN(FileSha256)=64),
                AccessCount int NOT NULL CHECK(AccessCount>=0), DraftCount int NOT NULL CHECK(DraftCount>=0),
                DocumentCount int NOT NULL CHECK(DocumentCount>=0), OcrCount int NOT NULL CHECK(OcrCount>=0),
                ActivityCount int NOT NULL CHECK(ActivityCount>=0),
                FOREIGN KEY(PeriodCode) REFERENCES dbo.ImportBatches(PeriodCode)
            );
            CREATE TABLE dbo.ImportedAccess(
                PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Created datetimeoffset NOT NULL, Submitted bit NOT NULL,
                PRIMARY KEY(PeriodCode,Code), FOREIGN KEY(PeriodCode) REFERENCES dbo.SqliteImportManifests(PeriodCode)
            );
            CREATE TABLE dbo.ImportedDrafts(
                PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, BaseRevision int NOT NULL CHECK(BaseRevision>=0),
                Saved datetimeoffset NOT NULL, Expires datetimeoffset NOT NULL, Payload nvarchar(max) NOT NULL,
                CHECK(Expires>Saved), CHECK(ISJSON(Payload)=1), PRIMARY KEY(PeriodCode,Code),
                FOREIGN KEY(PeriodCode,Code) REFERENCES dbo.ImportedAccess(PeriodCode,Code)
            );
            CREATE TABLE dbo.ImportedDocuments(
                PeriodCode nvarchar(32) NOT NULL, SourceId bigint NOT NULL CHECK(SourceId>=1),
                Code nvarchar(64) NOT NULL, OriginalRevision int NOT NULL CHECK(OriginalRevision>=1),
                Kind nvarchar(100) NOT NULL, Name nvarchar(180) NOT NULL, Mime nvarchar(64) NOT NULL,
                Uploaded datetimeoffset NOT NULL, Content varbinary(max) NOT NULL CHECK(DATALENGTH(Content) BETWEEN 1 AND 10485760),
                Sha256 nvarchar(64) NOT NULL CHECK(LEN(Sha256)=64), HasVersionSnapshot bit NOT NULL,
                PRIMARY KEY(PeriodCode,SourceId), FOREIGN KEY(PeriodCode,Code) REFERENCES dbo.Applications(PeriodCode,Code)
            );
            CREATE INDEX IX_ImportedDocuments_Application ON dbo.ImportedDocuments(PeriodCode,Code,SourceId);
            CREATE TABLE dbo.ImportedOcr(
                PeriodCode nvarchar(32) NOT NULL, DocumentId bigint NOT NULL, Page int NOT NULL CHECK(Page BETWEEN 1 AND 30),
                Text nvarchar(max) NOT NULL, Tsv nvarchar(max) NOT NULL, ReadAt datetimeoffset NOT NULL,
                PRIMARY KEY(PeriodCode,DocumentId,Page),
                FOREIGN KEY(PeriodCode,DocumentId) REFERENCES dbo.ImportedDocuments(PeriodCode,SourceId)
            );
            CREATE TABLE dbo.ImportedActivities(
                PeriodCode nvarchar(32) NOT NULL, SourceId bigint NOT NULL CHECK(SourceId>=1), Code nvarchar(64) NOT NULL,
                OriginalRevision int NOT NULL CHECK(OriginalRevision>=1), Officer nvarchar(64) NOT NULL,
                [Action] nvarchar(max) NOT NULL, OccurredAt datetimeoffset NOT NULL,
                PRIMARY KEY(PeriodCode,SourceId), FOREIGN KEY(PeriodCode,Code) REFERENCES dbo.Applications(PeriodCode,Code)
            );
            CREATE TABLE dbo.ImportedApplicantSnapshots(
                PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Revision int NOT NULL,
                Payload nvarchar(max) NOT NULL CHECK(ISJSON(Payload)=1), PRIMARY KEY(PeriodCode,Code,Revision),
                FOREIGN KEY(PeriodCode,Code,Revision) REFERENCES dbo.ApplicationVersions(PeriodCode,Code,Revision)
            );
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE dbo.ImportedApplicantSnapshots;
            DROP TABLE dbo.ImportedActivities;
            DROP TABLE dbo.ImportedOcr;
            DROP TABLE dbo.ImportedDocuments;
            DROP TABLE dbo.ImportedDrafts;
            DROP TABLE dbo.ImportedAccess;
            DROP TABLE dbo.SqliteImportManifests;
            """);
    }
}
