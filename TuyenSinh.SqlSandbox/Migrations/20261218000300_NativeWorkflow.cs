using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TuyenSinh.SqlSandbox.Migrations;

[DbContext(typeof(SandboxContext))]
[Migration("20261218000300_NativeWorkflow")]
public sealed class NativeWorkflow : Migration
{
    protected override void Up(MigrationBuilder m) => m.Sql("""
        CREATE TABLE dbo.WorkflowLeases(
            PeriodCode nvarchar(32) NOT NULL PRIMARY KEY,
            [Sequence] bigint NOT NULL,
            Officer nvarchar(64) NOT NULL,
            SessionHash nvarchar(64) NOT NULL,
            TokenHash nvarchar(64) NOT NULL,
            Until datetimeoffset NOT NULL,
            ExpectedVersion varbinary(8) NOT NULL CHECK(DATALENGTH(ExpectedVersion)=8),
            FOREIGN KEY(PeriodCode,[Sequence]) REFERENCES dbo.ReviewQueue(PeriodCode,[Sequence])
        );
        CREATE TABLE dbo.WorkflowEvents(
            Id bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
            PeriodCode nvarchar(32) NOT NULL,
            [Sequence] bigint NOT NULL,
            Officer nvarchar(64) NOT NULL,
            [Action] nvarchar(24) NOT NULL CHECK([Action] IN ('SUBMIT','RESUBMIT','CLAIM','EXPIRE','RENEW','RELEASE','COMPLETE')),
            OccurredAt datetimeoffset NOT NULL,
            FOREIGN KEY(PeriodCode,[Sequence]) REFERENCES dbo.ReviewQueue(PeriodCode,[Sequence])
        );
        CREATE INDEX IX_WorkflowEvents_Queue ON dbo.WorkflowEvents(PeriodCode,[Sequence]);
        CREATE TABLE dbo.WorkflowResults(
            PeriodCode nvarchar(32) NOT NULL,
            [Sequence] bigint NOT NULL,
            Officer nvarchar(64) NOT NULL,
            Outcome nvarchar(24) NOT NULL CHECK(Outcome IN ('Verified','NeedsCorrection')),
            Note nvarchar(500) NOT NULL,
            ItemsJson nvarchar(max) NOT NULL CHECK(ISJSON(ItemsJson)=1),
            OccurredAt datetimeoffset NOT NULL,
            PRIMARY KEY(PeriodCode,[Sequence]),
            FOREIGN KEY(PeriodCode,[Sequence]) REFERENCES dbo.ReviewQueue(PeriodCode,[Sequence])
        );
        """);
    protected override void Down(MigrationBuilder m) => m.Sql("""
        DROP TABLE dbo.WorkflowResults;
        DROP TABLE dbo.WorkflowEvents;
        DROP TABLE dbo.WorkflowLeases;
        """);
}
