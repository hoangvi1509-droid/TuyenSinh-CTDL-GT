using Microsoft.Data.SqlClient;
using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace TuyenSinh.Web.Services;

// Retain the public store type for Razor/DI compatibility. SQL and SQLite never share a file/database.
public sealed partial class SqliteWorkspaceStore
{
    private SqliteWorkspaceStore(SqlConnectionStringBuilder builder,TimeProvider? clock)
    {
        sqlServer=true;connectionString=builder.ConnectionString;reviewClock=clock??TimeProvider.System;
    }

    /// <summary>Opt-in SQL Server local Web compatibility store. Requires a pre-created dedicated empty demo database.
    /// Never imports, drops, creates databases, or falls back to SQLite.</summary>
    public static SqliteWorkspaceStore ForSqlServer(string raw,TimeProvider? clock=null)
    {
        if(string.IsNullOrWhiteSpace(raw))throw new InvalidOperationException("Thiếu TUYENSINH_WEB_SQLSERVER.");
        SqlConnectionStringBuilder b;
        try {b=new(raw);}catch(ArgumentException){throw new InvalidOperationException("Chuỗi kết nối SQL Server không hợp lệ.");}
        if(!Regex.IsMatch(b.DataSource.Trim(),@"^(?:(?:tcp:)?(?:127\.0\.0\.1|localhost)(?:,\d{1,5})?|(?:localhost|\.)\\[A-Za-z0-9_]+|\(localdb\)\\MSSQLLocalDB)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)
            || !Regex.IsMatch(b.InitialCatalog,@"^TuyenSinhWebDemo_[A-Za-z0-9_]{1,64}$",RegexOptions.CultureInvariant)
            || !string.IsNullOrWhiteSpace(b.AttachDBFilename) || !string.IsNullOrWhiteSpace(b.FailoverPartner))
            throw new InvalidOperationException("Chỉ SQL local với database riêng TuyenSinhWebDemo_<tên> đã tạo trước.");
        b.ConnectTimeout=5;b.ConnectRetryCount=0;b.PersistSecurityInfo=false;
        return new(b,clock);
    }

    // Pure reads can hold a shared application lock together. All writes (including DDL,
    // lease expiry and cleanup) keep the original exclusive lock on the same resource.
    private DbTransaction BeginStore(DbConnection c,bool readOnly=false)
    {
        if(!sqlServer)return c.BeginTransaction();
        var t=c.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            using var cmd=Command(c,t,"""
                DECLARE @result int;
                EXEC @result=sys.sp_getapplock @Resource=N'TuyenSinhWebDemo.v1',@LockMode=$mode,
                    @LockOwner='Transaction',@LockTimeout=5000,@DbPrincipal='public';
                SELECT @result;
                """,("$mode",readOnly?"Shared":"Exclusive"));
            if((int)cmd.ExecuteScalar()!<0)throw new InvalidOperationException("Kho SQL đang bận; hãy thử lại.");
            return t;
        }
        catch{t.Dispose();throw;}
    }
    private string LeaseValue(string raw)=>sqlServer?Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))):raw;

    // Only install this schema into an empty dedicated database; a marker identifies our layout.
    private const string SqlServerSchema="""
        IF OBJECT_ID(N'dbo.ts_web_marker',N'U') IS NULL
        BEGIN
            IF EXISTS(SELECT 1 FROM sys.tables WHERE is_ms_shipped=0)
                THROW 51000,N'Database không trống; từ chối khởi tạo kho demo.',1;
            CREATE TABLE dbo.ts_web_marker(id int PRIMARY KEY CHECK(id=1), schema_version int NOT NULL CHECK(schema_version=1));
            INSERT INTO dbo.ts_web_marker VALUES(1,1);
            CREATE TABLE dbo.workspace(
                id int PRIMARY KEY CHECK(id=1), version bigint NOT NULL CHECK(version>=1), snapshot nvarchar(max) NOT NULL CHECK(ISJSON(snapshot)=1));
            CREATE TABLE dbo.candidate_access(
                applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                phone nvarchar(10) NOT NULL, receipt_hash nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL UNIQUE CHECK(LEN(receipt_hash)=64),
                created_utc nvarchar(40) NOT NULL);
            CREATE TABLE dbo.candidate_drafts(
                applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 PRIMARY KEY REFERENCES dbo.candidate_access(applicant_id) ON DELETE CASCADE,
                base_revision int NOT NULL CHECK(base_revision>=0), etag nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL CHECK(LEN(etag)=32),
                saved_utc nvarchar(40) NOT NULL, expires_utc nvarchar(40) NOT NULL,
                payload nvarchar(max) NOT NULL CHECK(ISJSON(payload)=1 AND DATALENGTH(CONVERT(varchar(max),payload COLLATE Latin1_General_100_BIN2_UTF8))<=65536));
            CREATE INDEX idx_candidate_drafts_expiry ON dbo.candidate_drafts(expires_utc);
            CREATE TABLE dbo.review_hold(
                id int PRIMARY KEY CHECK(id=1), applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
                revision int NOT NULL CHECK(revision>=1), officer nvarchar(64) NOT NULL,
                session_id nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL CHECK(LEN(session_id)=64),
                token nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL CHECK(LEN(token)=64), until_utc bigint NOT NULL);
            CREATE TABLE dbo.review_activity(
                id bigint IDENTITY(1,1) PRIMARY KEY, applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
                revision int NOT NULL, officer nvarchar(64) NOT NULL, action nvarchar(max) NOT NULL, utc bigint NOT NULL);
            CREATE TABLE dbo.documents(
                id bigint IDENTITY(1,1) PRIMARY KEY, applicant_id nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
                revision int NOT NULL CHECK(revision>=1), kind nvarchar(100) NOT NULL, filename nvarchar(180) NOT NULL,
                mime nvarchar(64) NOT NULL, uploaded_utc nvarchar(40) NOT NULL,
                content varbinary(max) NOT NULL CHECK(DATALENGTH(content) BETWEEN 1 AND 10485760));
            CREATE INDEX idx_documents_applicant ON dbo.documents(applicant_id,revision);
            CREATE TABLE dbo.ocr_results(
                document_id bigint NOT NULL REFERENCES dbo.documents(id) ON DELETE CASCADE,
                page int NOT NULL CHECK(page BETWEEN 1 AND 30), [text] nvarchar(max) NOT NULL,
                tsv nvarchar(max) NOT NULL, read_utc nvarchar(40) NOT NULL, PRIMARY KEY(document_id,page));
        END
        IF NOT EXISTS(SELECT 1 FROM dbo.ts_web_marker WHERE id=1 AND schema_version IN (1,2))
            THROW 51001,N'Phiên bản kho SQL không hỗ trợ.',1;
        IF OBJECT_ID(N'dbo.review_basis',N'U') IS NULL
            CREATE TABLE dbo.review_basis(
                round_id bigint NOT NULL, applicant_id nvarchar(64) NOT NULL, revision int NOT NULL,
                field_id nvarchar(96) NOT NULL, document_id bigint NOT NULL REFERENCES dbo.documents(id) ON DELETE CASCADE,
                page_no int NOT NULL CHECK(page_no BETWEEN 1 AND 30), PRIMARY KEY(round_id,field_id));
        """;
}
