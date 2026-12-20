using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TuyenSinh.SqlSandbox.Migrations;
[DbContext(typeof(SandboxContext))]
[Migration("20261219000400_DetailedNative")]
public sealed class DetailedNative : Migration
{
    protected override void Up(MigrationBuilder m)=>m.Sql("""
        ALTER TABLE dbo.WorkflowResults ADD EvidenceJson nvarchar(max) NULL CONSTRAINT CK_WorkflowResults_EvidenceJson CHECK(EvidenceJson IS NULL OR ISJSON(EvidenceJson)=1);
        CREATE TABLE dbo.NativeForms(
            PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Revision int NOT NULL,
            Payload nvarchar(max) NOT NULL CHECK(ISJSON(Payload)=1),
            PRIMARY KEY(PeriodCode,Code,Revision),
            FOREIGN KEY(PeriodCode,Code,Revision) REFERENCES dbo.ApplicationVersions(PeriodCode,Code,Revision)
        );
        CREATE TABLE dbo.NativeDrafts(
            PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL,
            BaseRevision int NOT NULL CHECK(BaseRevision>=0), Step int NOT NULL CHECK(Step BETWEEN 1 AND 5),
            Payload nvarchar(max) NOT NULL CHECK(ISJSON(Payload)=1), Expires datetimeoffset NOT NULL,
            [RowVersion] rowversion NOT NULL,
            PRIMARY KEY(PeriodCode,Code), FOREIGN KEY(PeriodCode) REFERENCES dbo.AdmissionPeriods(Code)
        );
        CREATE TABLE dbo.NativeDocuments(
            PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Revision int NOT NULL,
            Id uniqueidentifier NOT NULL, Kind nvarchar(100) NOT NULL, Name nvarchar(180) NOT NULL, Mime nvarchar(64) NOT NULL,
            UploadedAt datetimeoffset NOT NULL, Sha256 nvarchar(64) NOT NULL CHECK(LEN(Sha256)=64), Content varbinary(max) NOT NULL CHECK(DATALENGTH(Content) BETWEEN 1 AND 10485760),
            PRIMARY KEY(PeriodCode,Code,Revision,Id),
            FOREIGN KEY(PeriodCode,Code,Revision) REFERENCES dbo.NativeForms(PeriodCode,Code,Revision)
        );
        CREATE TABLE dbo.NativeOcr(
            PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Revision int NOT NULL,
            Id uniqueidentifier NOT NULL, Page int NOT NULL CHECK(Page BETWEEN 1 AND 30),
            [Text] nvarchar(max) NOT NULL, Tsv nvarchar(max) NOT NULL, ReadAt datetimeoffset NOT NULL,
            PRIMARY KEY(PeriodCode,Code,Revision,Id,Page),
            FOREIGN KEY(PeriodCode,Code,Revision,Id) REFERENCES dbo.NativeDocuments(PeriodCode,Code,Revision,Id)
        );
        """);
    protected override void Down(MigrationBuilder m)=>m.Sql("""
        DROP TABLE dbo.NativeOcr;
        DROP TABLE dbo.NativeDocuments;
        DROP TABLE dbo.NativeDrafts;
        DROP TABLE dbo.NativeForms;
        ALTER TABLE dbo.WorkflowResults DROP CONSTRAINT CK_WorkflowResults_EvidenceJson;
        ALTER TABLE dbo.WorkflowResults DROP COLUMN EvidenceJson;
        """);
}
