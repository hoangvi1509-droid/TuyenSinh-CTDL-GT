using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.RegularExpressions;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed class IntakeClosedException : InvalidOperationException
{
    public IntakeClosedException():base("Đợt tuyển sinh đang đóng. Không thể nhận hồ sơ mới."){}
}

public sealed record Intake(int Id,string Name,DateTimeOffset Opens,DateTimeOffset Closes,bool Enabled,long Revision)
{
    public static readonly TimeSpan Vietnam=TimeSpan.FromHours(7);
    public bool Accepts(DateTimeOffset now)=>Enabled && Opens<=now && now<Closes;
    public string State(DateTimeOffset now)=>!Enabled?"Tạm đóng":now<Opens?"Chưa mở":now>=Closes?"Đã kết thúc":"Đang nhận phiếu";
    // The built-in intake is open from 1970 to 2100: say so instead of showing those dates.
    public string Schedule=>Closes.Year>=2100?"không giới hạn thời gian":$"{Opens.ToOffset(Vietnam):dd/MM/yyyy HH:mm} – {Closes.ToOffset(Vietnam):dd/MM/yyyy HH:mm} (giờ Việt Nam)";
}

public sealed class IntakeDirectory(SqliteWorkspaceStore root,DemoAccounts accounts)
{
    public List<Intake> All()=>root.Intakes();
    public Intake ById(int id)=>All().SingleOrDefault(x=>x.Id==id)??throw new InvalidOperationException("Không tìm thấy đợt tuyển sinh.");
    public SqliteWorkspaceStore For(ClaimsPrincipal actor)=>root.ForIntake(accounts.IntakeId(actor));
    public SqliteWorkspaceStore Resolve(string raw)
    {
        if(raw=="")return root;
        if(!int.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out int id) || id<0)
            throw new InvalidOperationException("Mã đợt không hợp lệ.");
        return root.ForIntake(ById(id).Id);
    }
    public Intake Save(ClaimsPrincipal actor,Intake proposed)
    {
        accounts.RequireAdmin(actor);
        return root.SaveIntake(proposed,actor.Identity!.Name!);
    }
}

public sealed partial class SqliteWorkspaceStore
{
    public int IntakeId {get;}
    private SqliteWorkspaceStore(SqliteWorkspaceStore root,int id)
    {
        notices=root.notices;connectionString=root.connectionString;sqlServer=root.sqlServer;reviewClock=root.reviewClock;IntakeId=id;
    }
    internal SqliteWorkspaceStore ForIntake(int id)
    {
        if(id<0 || IntakeId!=0)throw new InvalidOperationException("Mã đợt không hợp lệ.");
        if(id==0)return this;
        if(!Intakes().Any(x=>x.Id==id))throw new InvalidOperationException("Không có đợt tuyển sinh này.");
        return new(this,id);
    }

    // Each connection belongs to exactly one store, even when two circuits are concurrent.
    // Only server-issued numeric IDs are used in the identifier prefix. All user values
    // remain parameters. The original SQLite and SQL Server table names are kept for id 0.
    private sealed record IntakeScope(int Id);
    private static readonly ConditionalWeakTable<DbConnection,IntakeScope> Scopes=new();
    private static readonly Regex StoreObjects=new(
        @"(?<![\w$@])(?:selection_runs|selection_notices|selection_rules|selection_tracks|selection_choices|workspace|candidate_access|candidate_drafts|review_hold|review_assignments|review_waiters|review_policy|review_opinions|submission_receipts|review_drafts|duplicate_checks|appeal_cases|edit_history|review_activity|review_basis|documents|ocr_results|idx_candidate_drafts_expiry|idx_documents_applicant|ts_web_marker|CK_ts_web_schema_v2|rel_[a-z_]+)\b",
        RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    private static string ScopeSql(DbConnection c,string sql)
    {
        if(!Scopes.TryGetValue(c,out var scope))return sql;
        string number=scope.Id.ToString(CultureInfo.InvariantCulture);
        if(sql==SqlServerSchema)
        {
            // New namespaces are allowed only inside an existing authorised demo catalog.
            const string guard="IF EXISTS(SELECT 1 FROM sys.tables WHERE is_ms_shipped=0)";
            if(!sql.Contains(guard,StringComparison.Ordinal))throw new InvalidOperationException("Lược đồ kho đã thay đổi.");
            sql=sql.Replace(guard,"IF NOT EXISTS(SELECT 1 FROM dbo.admission_intakes WHERE id="+number+")");
        }
        return StoreObjects.Replace(sql,m=>"intake"+number+"_"+m.Value);
    }

    private static void EnsureDirectory(DbConnection c,DbTransaction t,bool server)
    {
        Execute(c,t,server?"""
            IF OBJECT_ID(N'dbo.admission_intakes',N'U') IS NULL
                CREATE TABLE dbo.admission_intakes(id int PRIMARY KEY, title nvarchar(100) NOT NULL, opens bigint NOT NULL,
                    closes bigint NOT NULL, enabled int NOT NULL, revision bigint NOT NULL, CHECK(opens<closes));
            """:"""
            CREATE TABLE IF NOT EXISTS admission_intakes(id INTEGER PRIMARY KEY,title TEXT NOT NULL,opens INTEGER NOT NULL,
                closes INTEGER NOT NULL,enabled INTEGER NOT NULL,revision INTEGER NOT NULL,CHECK(opens<closes));
            """);
        using var count=Command(c,t,"SELECT COUNT(*) FROM admission_intakes WHERE id=0");
        if(Convert.ToInt32(count.ExecuteScalar())==0)
            Execute(c,t,"INSERT INTO admission_intakes(id,title,opens,closes,enabled,revision) VALUES(0,$title,0,4102444800,1,1)",("$title","Đợt mặc định"));
        EnsureCandidateRoster(c,t,server);
        EnsureGovernance(c,t,server);
    }
    private static Intake ReadIntake(DbDataReader r)=>new(r.GetInt32(0),r.GetString(1),
        DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2)),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(3)),r.GetInt32(4)==1,r.GetInt64(5));
    internal List<Intake> Intakes()
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var rows=new List<Intake>();
        using(var cmd=Command(c,t,"SELECT id,title,opens,closes,enabled,revision FROM admission_intakes ORDER BY id"))
        using(var r=cmd.ExecuteReader())while(r.Read())rows.Add(ReadIntake(r));
        t.Commit();return rows;
    }
    public Intake CurrentIntake()=>Intakes().Single(x=>x.Id==IntakeId);
    private void RequireWindow(DbConnection c,DbTransaction t)
    {
        using var cmd=Command(c,t,"SELECT id,title,opens,closes,enabled,revision FROM admission_intakes WHERE id=$id",("$id",IntakeId));
        using var r=cmd.ExecuteReader();
        if(!r.Read() || !ReadIntake(r).Accepts(reviewClock.GetUtcNow()))
            throw new IntakeClosedException();
    }
    internal Intake SaveIntake(Intake input,string actor)
    {
        string name=input.Name.Trim();
        if(name.Length is <1 or >100 || name.Any(char.IsControl) || input.Opens.ToUnixTimeSeconds()>=input.Closes.ToUnixTimeSeconds())
            throw new ArgumentException("Nhập tên đợt 1–100 ký tự và thời điểm kết thúc sau thời điểm mở.");
        using var c=Open();using var t=BeginStore(c);
        using(var dup=Command(c,t,"SELECT COUNT(*) FROM admission_intakes WHERE title=$title AND id<>$i",("$title",name),("$i",input.Id)))
            if(Convert.ToInt32(dup.ExecuteScalar())>0)throw new InvalidOperationException("Tên đợt đã tồn tại.");
        int id=input.Id;bool create=id==-1;
        if(create)
        {
            using var next=Command(c,t,"SELECT MAX(id) FROM admission_intakes");
            id=checked(Convert.ToInt32(next.ExecuteScalar())+1);
        }
        string sql=create?
            "INSERT INTO admission_intakes(id,title,opens,closes,enabled,revision) VALUES($id,$n,$a,$b,$e,1)":
            "UPDATE admission_intakes SET title=$n,opens=$a,closes=$b,enabled=$e,revision=revision+1 WHERE id=$id AND revision=$v";
        using(var cmd=Command(c,t,sql,("$id",id),("$n",name),("$a",input.Opens.ToUnixTimeSeconds()),("$b",input.Closes.ToUnixTimeSeconds()),
            ("$e",input.Enabled?1:0),("$v",input.Revision)))
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Đợt đã thay đổi ở phiên khác. Hãy tải lại.");
        if(create)
        {
            SeedGrants(c,t);
            var store=new SqliteWorkspaceStore(this,id);
            Scopes.Add(c,new(id));
            store.Initialize(c,t);
        }
        AuditIntake(c,t,id,actor,create?"Tạo đợt":"Cập nhật đợt",name+" · "+(input.Enabled?"Nhận theo lịch":"Tạm đóng")+" · "+input.Schedule);
        t.Commit();
        return input with {Name=name,Id=id,Revision=create?1:input.Revision+1};
    }
}
