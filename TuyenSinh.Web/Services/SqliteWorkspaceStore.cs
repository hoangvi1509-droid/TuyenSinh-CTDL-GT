using Microsoft.Data.Sqlite;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record StoredWorkspace(long Version, AdmissionWorkspace Workspace);
public sealed record StoredDocument(long Id, string ApplicantId, int Revision, string Kind, string Name, string Mime, long Bytes, string UploadedUtc);
public sealed record DocumentContent(StoredDocument Info, byte[] Data);
public sealed record StoredOcr(string Text, string Tsv, string ReadUtc);
/// <summary>An account created at run time: a candidate who signed up, or staff created by an admin.
/// Only a salted PBKDF2 hash is stored, never the password.</summary>
public sealed record StoredAccount(string Name, string Role, string DisplayName, byte[] Salt, byte[] Hash, string? ApplicantId, string? Phone, string CreatedUtc, bool Active);

/// <summary>Kho cục bộ cho một chiến dịch demo. Mỗi lần ghi là một giao dịch SQLite;
/// version ngăn hai tab ghi đè bản chụp. Không dùng SQL để thay thế CTDL học phần.</summary>
public sealed class SqliteWorkspaceStore
{
    public const int MaxDocumentBytes = 10 * 1024 * 1024;
    public const long MaxTotalBytes = 100L * 1024 * 1024;
    public const int MaxDocuments = 200;
    public static readonly string[] Kinds = ["Bìa học bạ", "Học bạ lớp 10", "Học bạ lớp 11", "Học bạ lớp 12", "Chứng nhận gia đình liệt sĩ", "Danh sách thân nhân", "Bằng Tổ quốc ghi công", "IELTS", "Chứng từ khác"];
    private readonly string connectionString;
    public SqliteWorkspaceStore(string path)
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        connectionString = new SqliteConnectionStringBuilder { DataSource=full, ForeignKeys=true, DefaultTimeout=5 }.ToString();
    }
    private SqliteConnection Open()
    {
        var c = new SqliteConnection(connectionString); c.Open(); return c;
    }
    private static SqliteCommand Command(SqliteConnection c, SqliteTransaction t, string sql, params (string Key, object Value)[] args)
    {
        var cmd=c.CreateCommand();cmd.Transaction=t;cmd.CommandText=sql;
        foreach(var arg in args)cmd.Parameters.AddWithValue(arg.Key,arg.Value);
        return cmd;
    }
    public const string Schema = """
        CREATE TABLE IF NOT EXISTS workspace (
            id INTEGER PRIMARY KEY CHECK(id=1), version INTEGER NOT NULL CHECK(version>=1), snapshot TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS documents (
            id INTEGER PRIMARY KEY AUTOINCREMENT, applicant_id TEXT NOT NULL, revision INTEGER NOT NULL CHECK(revision>=1),
            kind TEXT NOT NULL, filename TEXT NOT NULL, mime TEXT NOT NULL, uploaded_utc TEXT NOT NULL,
            content BLOB NOT NULL CHECK(length(content) BETWEEN 1 AND 10485760)
        );
        CREATE INDEX IF NOT EXISTS idx_documents_applicant ON documents(applicant_id, revision);
        CREATE TABLE IF NOT EXISTS ocr_results (
            document_id INTEGER NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
            page INTEGER NOT NULL CHECK(page BETWEEN 1 AND 30), text TEXT NOT NULL, tsv TEXT NOT NULL, read_utc TEXT NOT NULL,
            PRIMARY KEY(document_id,page)
        );
        CREATE TABLE IF NOT EXISTS accounts (
            name TEXT PRIMARY KEY CHECK(length(name) BETWEEN 3 AND 32),
            role TEXT NOT NULL CHECK(role IN ('Candidate','Staff')),
            display_name TEXT NOT NULL CHECK(length(display_name) BETWEEN 1 AND 100),
            salt BLOB NOT NULL, hash BLOB NOT NULL,
            applicant_id TEXT UNIQUE, phone TEXT,
            created_utc TEXT NOT NULL, active INTEGER NOT NULL DEFAULT 1 CHECK(active IN (0,1))
        );
        """;
    // ---- Accounts (sign-up and admin-created staff). Not touched by a workspace reset.
    public List<StoredAccount> LoadAccounts()
    {
        using var c=Open();using var t=c.BeginTransaction();
        using(var cmd=Command(c,t,Schema))cmd.ExecuteNonQuery();
        var result=new List<StoredAccount>();
        using(var cmd=Command(c,t,"SELECT name,role,display_name,salt,hash,applicant_id,phone,created_utc,active FROM accounts ORDER BY created_utc,name"))
        using(var r=cmd.ExecuteReader())
            while(r.Read())result.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),(byte[])r[3],(byte[])r[4],r.IsDBNull(5)?null:r.GetString(5),r.IsDBNull(6)?null:r.GetString(6),r.GetString(7),r.GetInt64(8)==1));
        t.Commit();return result;
    }
    public void AddAccount(StoredAccount a)
    {
        using var c=Open();using var t=c.BeginTransaction();
        using(var cmd=Command(c,t,Schema))cmd.ExecuteNonQuery();
        using(var cmd=Command(c,t,"INSERT INTO accounts(name,role,display_name,salt,hash,applicant_id,phone,created_utc,active) VALUES($n,$r,$d,$s,$h,$a,$p,$c,$v)",
            ("$n",a.Name),("$r",a.Role),("$d",a.DisplayName),("$s",a.Salt),("$h",a.Hash),("$a",(object?)a.ApplicantId??DBNull.Value),("$p",(object?)a.Phone??DBNull.Value),("$c",a.CreatedUtc),("$v",a.Active?1:0)))
        {
            try{cmd.ExecuteNonQuery();}
            catch(SqliteException e) when(e.SqliteErrorCode==19){throw new InvalidOperationException("Tên đăng nhập hoặc mã hồ sơ đã có người dùng.");}
        }
        t.Commit();
    }
    public void SetAccountActive(string name,bool active)
    {
        using var c=Open();using var t=c.BeginTransaction();
        using(var cmd=Command(c,t,Schema))cmd.ExecuteNonQuery();
        using(var cmd=Command(c,t,"UPDATE accounts SET active=$v WHERE name=$n",("$v",active?1:0),("$n",name)))
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Không tìm thấy tài khoản.");
        t.Commit();
    }
    public StoredWorkspace LoadOrCreate()
    {
        using var c=Open();using var t=c.BeginTransaction();
        using(var cmd=Command(c,t,Schema))cmd.ExecuteNonQuery();
        using(var cmd=Command(c,t,"SELECT version,snapshot FROM workspace WHERE id=1"))
        using(var reader=cmd.ExecuteReader())
        {
            if(reader.Read()) {var result=new StoredWorkspace(reader.GetInt64(0),AdmissionWorkspace.Restore(reader.GetString(1)));reader.Close();t.Commit();return result;}
        }
        var sample=AdmissionWorkspace.Sample();
        using(var cmd=Command(c,t,"INSERT INTO workspace(id,version,snapshot) VALUES(1,1,$s)",("$s",sample.SnapshotJson())))cmd.ExecuteNonQuery();
        t.Commit();return new(1,sample);
    }
    private static string RequireVersion(SqliteConnection c, SqliteTransaction t,long version)
    {
        using var cmd=Command(c,t,"SELECT snapshot FROM workspace WHERE id=1 AND version=$v",("$v",version));
        return cmd.ExecuteScalar() as string ?? throw new InvalidOperationException("Dữ liệu đã thay đổi ở tab khác. Tải lại trang trước khi tiếp tục; xuất JSON nếu cần giữ thay đổi cục bộ.");
    }
    public long Save(AdmissionWorkspace workspace,long expectedVersion,bool reset=false)
    {
        if(!workspace.CheckInvariant())throw new InvalidOperationException("Không lưu bản chụp vi phạm bất biến.");
        string snapshot=workspace.SnapshotJson();
        // Kiểm tra bản chụp có thể phục dựng trước khi commit.
        _=AdmissionWorkspace.Restore(snapshot);
        using var c=Open();using var t=c.BeginTransaction();
        _=RequireVersion(c,t,expectedVersion);
        if(reset){using var erase=Command(c,t,"DELETE FROM documents");erase.ExecuteNonQuery();}
        using var cmd=Command(c,t,"UPDATE workspace SET version=version+1,snapshot=$s WHERE id=1 AND version=$v",("$s",snapshot),("$v",expectedVersion));
        if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Xung đột phiên bản dữ liệu.");
        t.Commit();return checked(expectedVersion+1);
    }
    private static Applicant RequireApplicant(SqliteConnection c,SqliteTransaction t,long version,string id)
        => AdmissionWorkspace.Restore(RequireVersion(c,t,version)).Find(id) ?? throw new InvalidOperationException("Hồ sơ chưa được lưu.");
    public static string MimeFor(string name,byte[] bytes)
    {
        string ext=Path.GetExtension(name).ToLowerInvariant();var b=bytes.AsSpan();
        if(ext==".pdf" && b.StartsWith("%PDF-"u8))return "application/pdf";
        if(ext==".png" && b.StartsWith(new byte[]{137,80,78,71,13,10,26,10}))return "image/png";
        if((ext is ".jpg" or ".jpeg") && b.StartsWith(new byte[]{255,216,255}))return "image/jpeg";
        if(ext==".webp" && b.Length>=12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8))return "image/webp";
        throw new ArgumentException("Định dạng hoặc chữ ký đầu tệp không hợp lệ. Chỉ nhận PDF/JPG/PNG/WebP.");
    }
    public long AddDocument(long version,string applicantId,int revision,string kind,string name,byte[] data)
    {
        if(data.Length is <1 or >MaxDocumentBytes)throw new ArgumentException("Tệp tối đa 10 MB.");
        bool known=false;foreach(var k in Kinds)if(k==kind)known=true;
        if(!known)throw new ArgumentException("Chọn loại chứng từ.");
        name=Path.GetFileName(name.Replace('\\','/'));if(string.IsNullOrWhiteSpace(name)||name.Length>180)throw new ArgumentException("Tên tệp không hợp lệ.");
        foreach(char ch in name)if(char.IsControl(ch))throw new ArgumentException("Tên tệp không hợp lệ.");
        string mime=MimeFor(name,data);
        using var c=Open();using var t=c.BeginTransaction();var a=RequireApplicant(c,t,version,applicantId);
        if(a.Revision!=revision || a.Status is FileStatus.Verified or FileStatus.Archived)throw new InvalidOperationException("Chỉ đính kèm vào phiên bản phiếu hiện hành đang chờ hoặc cần bổ sung.");
        using(var limits=Command(c,t,"SELECT count(*),coalesce(sum(length(content)),0) FROM documents"))
        using(var r=limits.ExecuteReader()) {r.Read();if(r.GetInt64(0)>=MaxDocuments||r.GetInt64(1)+data.Length>MaxTotalBytes)throw new InvalidOperationException("Kho demo đã đạt giới hạn 200 tệp hoặc 100 MB.");}
        using(var cmd=Command(c,t,"INSERT INTO documents(applicant_id,revision,kind,filename,mime,uploaded_utc,content) VALUES($a,$r,$k,$n,$m,$u,$b)",("$a",a.Id),("$r",revision),("$k",kind),("$n",name),("$m",mime),("$u",DateTimeOffset.UtcNow.ToString("O")),("$b",data)))cmd.ExecuteNonQuery();
        using var key=Command(c,t,"SELECT last_insert_rowid()");long id=(long)key.ExecuteScalar()!;t.Commit();return id;
    }
    private const string Metadata="id,applicant_id,revision,kind,filename,mime,length(content),uploaded_utc";
    private static StoredDocument Info(SqliteDataReader r)=>new(r.GetInt64(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetInt64(6),r.GetString(7));
    public List<StoredDocument> Documents(long version,string applicantId)
    {
        using var c=Open();using var t=c.BeginTransaction();var a=RequireApplicant(c,t,version,applicantId);
        var result=new List<StoredDocument>();using var cmd=Command(c,t,$"SELECT {Metadata} FROM documents WHERE applicant_id=$a ORDER BY id DESC",("$a",a.Id));
        using(var r=cmd.ExecuteReader())while(r.Read())result.Add(Info(r));t.Commit();return result;
    }
    public DocumentContent GetDocument(long version,string applicantId,long id)
    {
        using var c=Open();using var t=c.BeginTransaction();var a=RequireApplicant(c,t,version,applicantId);
        using var cmd=Command(c,t,$"SELECT {Metadata},content FROM documents WHERE applicant_id=$a AND id=$id",("$a",a.Id),("$id",id));
        using var r=cmd.ExecuteReader();if(!r.Read())throw new InvalidOperationException("Không tìm thấy tệp trong hồ sơ này.");
        var result=new DocumentContent(Info(r),(byte[])r.GetValue(8));r.Close();t.Commit();return result;
    }
    private static void RequireDocument(SqliteConnection c,SqliteTransaction t,long version,string applicantId,long id,int page)
    {
        var a=RequireApplicant(c,t,version,applicantId);
        using var cmd=Command(c,t,"SELECT mime FROM documents WHERE applicant_id=$a AND id=$id",("$a",a.Id),("$id",id));
        string mime=cmd.ExecuteScalar() as string ?? throw new InvalidOperationException("Không tìm thấy tệp.");
        if(page is <1 or >30 || (mime!="application/pdf"&&page!=1))throw new ArgumentException("Trang OCR không hợp lệ.");
    }
    public void SaveOcr(long version,string applicantId,long id,int page,LocalOcrResult result)
    {
        if(result.Text.Length>40000||result.Tsv.Length>2_000_000)throw new ArgumentException("Kết quả OCR vượt giới hạn.");
        using var c=Open();using var t=c.BeginTransaction();RequireDocument(c,t,version,applicantId,id,page);
        using(var quota=Command(c,t,"SELECT coalesce(sum(length(CAST(text AS BLOB))+length(CAST(tsv AS BLOB))),0) FROM ocr_results WHERE NOT(document_id=$id AND page=$p)",("$id",id),("$p",page)))
        {if((long)quota.ExecuteScalar()!+System.Text.Encoding.UTF8.GetByteCount(result.Text)+System.Text.Encoding.UTF8.GetByteCount(result.Tsv)>50L*1024*1024)throw new InvalidOperationException("Kho OCR đã đạt giới hạn 50 MB.");}
        using var cmd=Command(c,t,"INSERT INTO ocr_results(document_id,page,text,tsv,read_utc) VALUES($id,$p,$x,$s,$u) ON CONFLICT(document_id,page) DO UPDATE SET text=excluded.text,tsv=excluded.tsv,read_utc=excluded.read_utc",("$id",id),("$p",page),("$x",result.Text),("$s",result.Tsv),("$u",DateTimeOffset.UtcNow.ToString("O")));
        cmd.ExecuteNonQuery();t.Commit();
    }
    public StoredOcr? GetOcr(long version,string applicantId,long id,int page)
    {
        using var c=Open();using var t=c.BeginTransaction();RequireDocument(c,t,version,applicantId,id,page);
        using var cmd=Command(c,t,"SELECT text,tsv,read_utc FROM ocr_results WHERE document_id=$id AND page=$p",("$id",id),("$p",page));
        using var r=cmd.ExecuteReader();StoredOcr? result=r.Read()?new(r.GetString(0),r.GetString(1),r.GetString(2)):null;r.Close();t.Commit();return result;
    }
}
