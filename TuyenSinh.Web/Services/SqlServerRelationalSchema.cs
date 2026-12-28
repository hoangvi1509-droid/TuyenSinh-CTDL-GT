using System.Data.Common;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed partial class SqliteWorkspaceStore
{
    private static int SchemaVersion(DbConnection c,DbTransaction t)
    {
        using var cmd=Command(c,t,"SELECT schema_version FROM dbo.ts_web_marker WHERE id=1");
        return (int)cmd.ExecuteScalar()!;
    }
    private static void UpgradeRelational(DbConnection c,DbTransaction t,AdmissionWorkspace ws)
    {
        // DDL, backfill, comparison and marker bump are in the same locked RC5 transaction.
        Execute(c,t,RelationalSchema);
        for(int i=0;i<Exam2026.Subjects.Length;i++)
            Execute(c,t,"INSERT INTO dbo.rel_subjects(subject_id,name) VALUES($id,$name)",("$id",i+1),("$name",Exam2026.Subjects[i]));
        WriteRelational(c,t,ws,false);
        Execute(c,t,"""
            CREATE VIEW dbo.rel_document_versions AS
            SELECT d.id,d.applicant_id,d.revision,d.kind,d.filename,d.mime,
                CONVERT(bit,CASE WHEN v.code IS NULL THEN 0 ELSE 1 END) AS has_version_snapshot
            FROM dbo.documents d LEFT JOIN dbo.rel_versions v ON d.applicant_id=v.code AND d.revision=v.revision;
            """);
        Execute(c,t,"""
            CREATE VIEW dbo.rel_review_versions AS
            SELECT r.[sequence],r.code,r.revision,r.outcome,
                CONVERT(bit,CASE WHEN v.code IS NULL THEN 0 ELSE 1 END) AS has_version_snapshot
            FROM dbo.rel_reviews r LEFT JOIN dbo.rel_versions v ON r.code=v.code AND r.revision=v.revision;
            """);
        // RC5 used an unnamed CHECK(schema_version=1). Bump it so older executables refuse v2,
        // rather than silently updating the old snapshot and making the relational model stale.
        Execute(c,t,"""
            DECLARE @ck sysname;
            SELECT @ck=name FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.ts_web_marker')
                AND definition LIKE '%schema_version%';
            IF @ck IS NULL THROW 51002,N'Marker không hợp lệ.',1;
            DECLARE @ddl nvarchar(max)=N'ALTER TABLE dbo.ts_web_marker DROP CONSTRAINT '+QUOTENAME(@ck);
            EXEC sys.sp_executesql @ddl;
            ALTER TABLE dbo.ts_web_marker ADD CONSTRAINT CK_ts_web_schema_v2 CHECK(schema_version IN (1,2));
            UPDATE dbo.ts_web_marker SET schema_version=2 WHERE id=1 AND schema_version=1;
            """);
    }
    private static void Execute(DbConnection c,DbTransaction t,string sql,params (string Key,object Value)[] args)
    {using var cmd=Command(c,t,sql,args);cmd.ExecuteNonQuery();}

    private const string RelationalSchema="""
        CREATE TABLE dbo.rel_subjects(
            subject_id int NOT NULL PRIMARY KEY CHECK(subject_id BETWEEN 1 AND 10),
            name nvarchar(64) NOT NULL UNIQUE);
        CREATE TABLE dbo.rel_versions(
            code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL, revision int NOT NULL CHECK(revision>=1),
            name nvarchar(100) NOT NULL, sample_group nvarchar(32) NOT NULL,
            score1 decimal(18,8) NOT NULL CHECK(score1 BETWEEN 0 AND 10),
            score2 decimal(18,8) NOT NULL CHECK(score2 BETWEEN 0 AND 10),
            score3 decimal(18,8) NOT NULL CHECK(score3 BETWEEN 0 AND 10),
            has_ranking_scores bit NOT NULL, declaration nvarchar(max) NOT NULL CHECK(ISJSON(declaration)=1),
            PRIMARY KEY(code,revision));
        CREATE TABLE dbo.rel_academic_years(
            code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL, revision int NOT NULL,
            grade int NOT NULL CHECK(grade BETWEEN 10 AND 12),
            school nvarchar(max) NOT NULL, school_code nvarchar(max) NOT NULL, region nvarchar(max) NOT NULL,
            province_code nvarchar(max) NOT NULL, period nvarchar(max) NOT NULL,
            academic nvarchar(max) NOT NULL, conduct nvarchar(max) NOT NULL,
            hk1_academic nvarchar(max) NOT NULL, hk1_conduct nvarchar(max) NOT NULL,
            PRIMARY KEY(code,revision,grade),
            FOREIGN KEY(code,revision) REFERENCES dbo.rel_versions(code,revision));
        CREATE TABLE dbo.rel_academic_scores(
            code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL, revision int NOT NULL, grade int NOT NULL,
            subject_id int NOT NULL REFERENCES dbo.rel_subjects(subject_id),
            term int NOT NULL CHECK(term BETWEEN 0 AND 3), score decimal(18,8) NULL CHECK(score BETWEEN 0 AND 10),
            PRIMARY KEY(code,revision,grade,term,subject_id),
            FOREIGN KEY(code,revision,grade) REFERENCES dbo.rel_academic_years(code,revision,grade));
        CREATE TABLE dbo.rel_current(
            code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL PRIMARY KEY, revision int NOT NULL,
            ordinal int NOT NULL UNIQUE CHECK(ordinal>=1),
            state int NOT NULL CHECK(state BETWEEN 0 AND 3), has_documents bit NOT NULL,
            evidence nvarchar(max) NULL CHECK(evidence IS NULL OR ISJSON(evidence)=1),
            check_json nvarchar(max) NULL CHECK(check_json IS NULL OR ISJSON(check_json)=1),
            UNIQUE(code,revision), FOREIGN KEY(code,revision) REFERENCES dbo.rel_versions(code,revision));
        CREATE TABLE dbo.rel_fifo(
            position bigint NOT NULL PRIMARY KEY CHECK(position>=1),
            code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL UNIQUE, revision int NOT NULL,
            FOREIGN KEY(code,revision) REFERENCES dbo.rel_current(code,revision));
        CREATE TABLE dbo.rel_audit(
            [sequence] bigint NOT NULL PRIMARY KEY CHECK([sequence]>=1),
            code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL REFERENCES dbo.rel_current(code),
            occurred_at nvarchar(40) NOT NULL, action nvarchar(max) NOT NULL,
            UNIQUE([sequence],code));
        CREATE TABLE dbo.rel_reviews(
            [sequence] bigint NOT NULL PRIMARY KEY, code nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
            revision int NOT NULL CHECK(revision>=1), occurred_at nvarchar(40) NOT NULL,
            outcome int NOT NULL CHECK(outcome IN (1,2)), note nvarchar(500) NOT NULL,
            FOREIGN KEY([sequence],code) REFERENCES dbo.rel_audit([sequence],code));
        CREATE TABLE dbo.rel_review_items(
            [sequence] bigint NOT NULL REFERENCES dbo.rel_reviews([sequence]), ordinal int NOT NULL CHECK(ordinal>=1),
            field nvarchar(max) NOT NULL, declared nvarchar(max) NOT NULL, evidence nvarchar(max) NOT NULL, matches bit NOT NULL,
            PRIMARY KEY([sequence],ordinal));
        """;
}
