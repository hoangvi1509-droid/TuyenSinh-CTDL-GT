using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TuyenSinh.SqlSandbox.Migrations;

/// <summary>Migration thủ công cho SQL Server 2022 sandbox. Không áp dụng vào kho ứng dụng.</summary>
[DbContext(typeof(SandboxContext))]
[Migration("20261218000100_InitialRelational")]
public sealed class InitialRelational : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE dbo.AdmissionPeriods (
                Code nvarchar(32) NOT NULL PRIMARY KEY,
                Name nvarchar(120) NOT NULL,
                NextSequence bigint NOT NULL CHECK (NextSequence>=1),
                [RowVersion] rowversion NOT NULL
            );
            CREATE TABLE dbo.Applications (
                PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL,
                State nvarchar(24) NOT NULL CHECK (State IN ('Pending','NeedsCorrection','Verified','Archived')),
                CurrentRevision int NULL CHECK (CurrentRevision>=1),
                [RowVersion] rowversion NOT NULL,
                CONSTRAINT PK_Applications PRIMARY KEY (PeriodCode,Code),
                CONSTRAINT FK_Application_Period FOREIGN KEY (PeriodCode) REFERENCES dbo.AdmissionPeriods(Code)
            );
            CREATE TABLE dbo.ApplicationVersions (
                PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Revision int NOT NULL CHECK(Revision>=1),
                Name nvarchar(200) NOT NULL, SampleGroup nvarchar(32) NOT NULL,
                Score1 decimal(18,8) NOT NULL CHECK (Score1 BETWEEN 0 AND 10),
                Score2 decimal(18,8) NOT NULL CHECK (Score2 BETWEEN 0 AND 10),
                Score3 decimal(18,8) NOT NULL CHECK (Score3 BETWEEN 0 AND 10),
                HasRankingScores bit NOT NULL, HasDocuments bit NOT NULL, HasDetailedForm bit NOT NULL,
                CONSTRAINT PK_ApplicationVersions PRIMARY KEY (PeriodCode,Code,Revision),
                CONSTRAINT FK_Version_Application FOREIGN KEY (PeriodCode,Code) REFERENCES dbo.Applications(PeriodCode,Code)
            );
            ALTER TABLE dbo.Applications ADD CONSTRAINT FK_Application_CurrentVersion
                FOREIGN KEY (PeriodCode,Code,CurrentRevision) REFERENCES dbo.ApplicationVersions(PeriodCode,Code,Revision);
            CREATE INDEX IX_Application_PeriodState ON dbo.Applications(PeriodCode,State);
            CREATE TABLE dbo.AcademicYears (
                PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Revision int NOT NULL,
                Grade int NOT NULL CHECK (Grade BETWEEN 10 AND 12),
                DeclaredSchool nvarchar(200) NOT NULL, SchoolCode nvarchar(64) NOT NULL,
                Region nvarchar(64) NOT NULL, ProvinceCode nvarchar(64) NOT NULL,
                ReportingPeriod nvarchar(32) NOT NULL, Academic nvarchar(64) NOT NULL, Conduct nvarchar(64) NOT NULL,
                Term1Academic nvarchar(64) NOT NULL, Term1Conduct nvarchar(64) NOT NULL,
                CONSTRAINT PK_AcademicYears PRIMARY KEY (PeriodCode,Code,Revision,Grade),
                CONSTRAINT FK_Year_Version FOREIGN KEY (PeriodCode,Code,Revision) REFERENCES dbo.ApplicationVersions(PeriodCode,Code,Revision)
            );
            CREATE TABLE dbo.Subjects (Id int NOT NULL PRIMARY KEY, Name nvarchar(64) NOT NULL UNIQUE);
            CREATE TABLE dbo.AcademicScores (
                PeriodCode nvarchar(32) NOT NULL, Code nvarchar(64) NOT NULL, Revision int NOT NULL, Grade int NOT NULL,
                SubjectId int NOT NULL, Term nvarchar(16) NOT NULL CHECK(Term IN ('FULL_YEAR','HK1','HK2','REASSESSMENT')),
                Score decimal(18,8) NULL CHECK (Score BETWEEN 0 AND 10),
                CONSTRAINT PK_AcademicScores PRIMARY KEY (PeriodCode,Code,Revision,Grade,SubjectId,Term),
                CONSTRAINT FK_Score_Year FOREIGN KEY (PeriodCode,Code,Revision,Grade) REFERENCES dbo.AcademicYears(PeriodCode,Code,Revision,Grade),
                CONSTRAINT FK_Score_Subject FOREIGN KEY (SubjectId) REFERENCES dbo.Subjects(Id)
            );
            CREATE TABLE dbo.ReviewQueue (
                PeriodCode nvarchar(32) NOT NULL, [Sequence] bigint NOT NULL CHECK ([Sequence]>=1),
                Code nvarchar(64) NOT NULL, Revision int NOT NULL, Active bit NOT NULL,
                CONSTRAINT PK_ReviewQueue PRIMARY KEY (PeriodCode,[Sequence]),
                CONSTRAINT FK_Queue_Version FOREIGN KEY (PeriodCode,Code,Revision) REFERENCES dbo.ApplicationVersions(PeriodCode,Code,Revision)
            );
            CREATE UNIQUE INDEX UX_Queue_ActiveApplication ON dbo.ReviewQueue(PeriodCode,Code) WHERE Active=1;
            CREATE INDEX IX_Queue_FIFO ON dbo.ReviewQueue(PeriodCode,Active,[Sequence]);
            CREATE TABLE dbo.LegacyReviews (
                PeriodCode nvarchar(32) NOT NULL, [Sequence] bigint NOT NULL, Code nvarchar(64) NOT NULL,
                OriginalRevision int NOT NULL CHECK(OriginalRevision>=1),
                OccurredAt datetimeoffset NOT NULL, Outcome nvarchar(24) NOT NULL CHECK(Outcome IN ('NeedsCorrection','Verified')),
                Note nvarchar(500) NOT NULL, HasVersionSnapshot bit NOT NULL,
                CONSTRAINT PK_LegacyReviews PRIMARY KEY(PeriodCode,[Sequence]),
                CONSTRAINT FK_LegacyReview_Application FOREIGN KEY (PeriodCode,Code) REFERENCES dbo.Applications(PeriodCode,Code)
            );
            CREATE TABLE dbo.LegacyChecks (
                PeriodCode nvarchar(32) NOT NULL, [Sequence] bigint NOT NULL, Ordinal int NOT NULL CHECK(Ordinal>=1),
                Field nvarchar(max) NOT NULL, Declared nvarchar(max) NOT NULL, Evidence nvarchar(max) NOT NULL, Matches bit NOT NULL,
                CONSTRAINT PK_LegacyChecks PRIMARY KEY(PeriodCode,[Sequence],Ordinal),
                CONSTRAINT FK_Check_Review FOREIGN KEY (PeriodCode,[Sequence]) REFERENCES dbo.LegacyReviews(PeriodCode,[Sequence])
            );
            CREATE TABLE dbo.LegacyAudit (
                PeriodCode nvarchar(32) NOT NULL, [Sequence] bigint NOT NULL, Code nvarchar(64) NOT NULL,
                OccurredAt datetimeoffset NOT NULL, [Action] nvarchar(max) NOT NULL,
                CONSTRAINT PK_LegacyAudit PRIMARY KEY(PeriodCode,[Sequence]),
                CONSTRAINT FK_LegacyAudit_Application FOREIGN KEY (PeriodCode,Code) REFERENCES dbo.Applications(PeriodCode,Code)
            );
            CREATE TABLE dbo.ImportBatches (
                PeriodCode nvarchar(32) NOT NULL PRIMARY KEY,
                SourceSha256 nvarchar(64) NOT NULL CHECK(LEN(SourceSha256)=64),
                ApplicationCount int NOT NULL CHECK(ApplicationCount>=0),
                QueueCount int NOT NULL CHECK(QueueCount>=0),
                ScoreCount int NOT NULL CHECK(ScoreCount>=0),
                ReviewCount int NOT NULL CHECK(ReviewCount>=0),
                AuditCount int NOT NULL CHECK(AuditCount>=0),
                CONSTRAINT FK_Batch_Period FOREIGN KEY(PeriodCode) REFERENCES dbo.AdmissionPeriods(Code)
            );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE dbo.ImportBatches;
            DROP TABLE dbo.LegacyChecks;
            DROP TABLE dbo.LegacyReviews;
            DROP TABLE dbo.LegacyAudit;
            DROP TABLE dbo.ReviewQueue;
            DROP TABLE dbo.AcademicScores;
            DROP TABLE dbo.AcademicYears;
            DROP TABLE dbo.Subjects;
            ALTER TABLE dbo.Applications DROP CONSTRAINT FK_Application_CurrentVersion;
            DROP TABLE dbo.ApplicationVersions;
            DROP TABLE dbo.Applications;
            DROP TABLE dbo.AdmissionPeriods;
            """);
    }
}
