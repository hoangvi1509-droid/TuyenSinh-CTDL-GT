using System.Data.Common;
using System.Security.Claims;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public enum DuplicateDecision { Check=1, Distinct=2, Resolved=3 }
public sealed record ReviewIdentity(string Id,int Revision,string Name,string Birth,string School,FileStatus Status)
{
    public static ReviewIdentity From(Applicant a)=>new(a.Id,a.Revision,a.Name,a.Registration!.BirthDate,a.Registration.School,a.Status);
}
public sealed record ImageDimensions(int LeftWidth,int LeftHeight,int RightWidth,int RightHeight);
public sealed record SharedDocument(string LeftKind,string RightKind,long LeftId,long RightId)
{
    public ImageDimensions? Visual {get;init;}
}
public sealed record DuplicatePair(ReviewIdentity Left,ReviewIdentity Right,Similarity Signal,
    long EventId=0,DuplicateDecision? Decision=null,string? Officer=null,SharedDocument? Shared=null)
{
    public string Reason=>Signal switch {
        Similarity.SameNameAndBirth=>"Họ tên sau chuẩn hóa và ngày sinh trùng nhau.",
        Similarity.SimilarImage=>"Hai phiếu có ảnh chứng từ gần giống nhau.",
        Similarity.SharedDocument=>"Hai phiếu có tệp giống hệt nhau.",
        Similarity.NameTypo=>"Cùng ngày sinh và trường lớp 12. Họ tên lệch một ký tự.",
        _=>"Cùng họ tên và trường lớp 12. Có thể đã đảo ngày và tháng sinh."};
}

public sealed class DuplicateReviews(SqliteWorkspaceStore store,DemoAccounts accounts)
{
    private (string Name,string Session) Authorize(ClaimsPrincipal actor,bool inbox)
    {
        accounts.RequireIntake(actor,store.IntakeId);
        if(inbox)accounts.RequireAdmin(actor);else accounts.RequireStaff(actor);
        return (actor.Identity!.Name!,actor.FindFirstValue(AdmissionRoles.SessionClaim)!);
    }
    public List<DuplicatePair> Read(ClaimsPrincipal actor,string? token)
    {
        var a=Authorize(actor,token is null);
        var result=store.DuplicateList(a.Name,a.Session,token);
        Authorize(actor,token is null);
        return result;
    }
    public void Decide(ClaimsPrincipal actor,string? token,DuplicatePair pair,DuplicateDecision choice)
    {
        var a=Authorize(actor,token is null);
        if(!Enum.IsDefined(choice) || (choice==DuplicateDecision.Resolved && token is not null))
            throw new UnauthorizedAccessException("Chỉ quản trị viên được đóng yêu cầu xác minh.");
        store.SaveDuplicate(a.Name,a.Session,token,pair,choice);
    }
}

public sealed partial class SqliteWorkspaceStore
{
    private void EnsureDuplicateChecks(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.duplicate_checks',N'U') IS NULL
                CREATE TABLE dbo.duplicate_checks(
                    event_id bigint IDENTITY(1,1) PRIMARY KEY,code_a nvarchar(64) NOT NULL,rev_a int NOT NULL,
                    code_b nvarchar(64) NOT NULL,rev_b int NOT NULL,decision int NOT NULL CHECK(decision BETWEEN 1 AND 3),
                    officer nvarchar(64) NOT NULL,utc bigint NOT NULL);
            """:"""
            CREATE TABLE IF NOT EXISTS duplicate_checks(
                event_id INTEGER PRIMARY KEY AUTOINCREMENT,code_a TEXT NOT NULL,rev_a INTEGER NOT NULL,
                code_b TEXT NOT NULL,rev_b INTEGER NOT NULL,decision INTEGER NOT NULL CHECK(decision BETWEEN 1 AND 3),
                officer TEXT NOT NULL,utc INTEGER NOT NULL);
            """);
    }
    private sealed record PairEvent(long Id,string First,int RevA,string Second,int RevB,DuplicateDecision Choice,string Officer);
    private static List<PairEvent> LatestEvents(DbConnection c,DbTransaction t,string? id)
    {
        string filter=id is null?"":" WHERE code_a=$i OR code_b=$i";
        using var cmd=Command(c,t,"SELECT event_id,code_a,rev_a,code_b,rev_b,decision,officer FROM duplicate_checks WHERE event_id IN "+
            "(SELECT MAX(event_id) FROM duplicate_checks"+filter+" GROUP BY code_a,rev_a,code_b,rev_b) ORDER BY event_id DESC",
            id is null?Array.Empty<(string,object)>():[("$i",id)]);
        var rows=new List<PairEvent>();
        using var r=cmd.ExecuteReader();
        while(r.Read())rows.Add(new(r.GetInt64(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetInt32(4),(DuplicateDecision)r.GetInt32(5),r.GetString(6)));
        return rows;
    }

    // Compare bytes in the intake-scoped database, including legacy/imported documents.
    // Only metadata about a matching pair leaves the database. Never load BLOBs into the UI.
    private List<(string Id,int Revision,SharedDocument Match)> MatchingFiles(
        DbConnection c,DbTransaction t,string id,int revision,string? other=null)
    {
        string size=sqlServer?"DATALENGTH":"length";
        string filter=other is null?"":" AND b.applicant_id=$other";
        using var cmd=Command(c,t,$"""
            SELECT b.applicant_id,b.revision,a.kind,b.kind,a.id,b.id
            FROM documents a JOIN documents b ON a.applicant_id<>b.applicant_id
             AND {size}(a.content)={size}(b.content) AND a.content=b.content
            WHERE a.applicant_id=$id AND a.revision=$rev{filter}
            ORDER BY b.applicant_id,b.revision,
                     CASE WHEN a.id>b.id THEN a.id ELSE b.id END DESC,a.id DESC,b.id DESC
            """,("$id",id),("$rev",revision));
        if(other is not null)
        {
            var param=cmd.CreateParameter();
            param.ParameterName=sqlServer?"@other":"$other";param.Value=other;cmd.Parameters.Add(param);
        }
        var rows=new List<(string Id,int Revision,SharedDocument Match)>();
        using var reader=cmd.ExecuteReader();
        while(reader.Read())
        {
            string key=reader.GetString(0);int rev=reader.GetInt32(1);
            if(rows.Count>0 && rows[^1].Id==key && rows[^1].Revision==rev)continue;
            rows.Add((key,rev,new(reader.GetString(2),reader.GetString(3),reader.GetInt64(4),reader.GetInt64(5))));
        }
        return rows;
    }

    private static DuplicatePair? ComparePair(Applicant? left,Applicant? right,List<PairEvent> decisions,
        List<(string Id,int Revision,SharedDocument Match)> files,Dictionary<string,List<IndexedImage>> images)
    {
        if(left?.Registration is null || right?.Registration is null || left.Id==right.Id)return null;
        var shared=left.Status==FileStatus.Archived || right.Status==FileStatus.Archived ? null :
            (files.Find(x=>x.Id==right.Id && x.Revision==right.Revision).Match ?? SimilarFiles(left.Id,right.Id,images));
        var identity=DuplicateScreening.Compare(left,right);
        if(identity is null && shared is null)return null;
        var signal=identity??(shared?.Visual is null?Similarity.SharedDocument:Similarity.SimilarImage);
        var (a,b)=string.CompareOrdinal(left.Id,right.Id)<0?(left,right):(right,left);
        var prior=decisions.Find(r=>r.First==a.Id && r.RevA==a.Revision && r.Second==b.Id && r.RevB==b.Revision);
        return new(ReviewIdentity.From(left),ReviewIdentity.From(right),signal,prior?.Id??0,prior?.Choice,prior?.Officer,shared);
    }
    internal List<DuplicatePair> DuplicateList(string officer,string session,string? token)
    {
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var ws=ReadWorkspace(c,t).Workspace;
        var rows=new List<DuplicatePair>();
        if(token is not null)
        {
            var lease=RequireLease(c,t,officer,session,token,reviewClock.GetUtcNow());
            var left=ws.Find(lease.Hold.ApplicantId);
            var events=LatestEvents(c,t,lease.Hold.ApplicantId);
            var files=MatchingFiles(c,t,lease.Hold.ApplicantId,lease.Hold.Revision);
            var images=CurrentImages(c,t,ws,lease.Hold.ApplicantId);
            foreach(var other in ws.All())
                if(ComparePair(left,other,events,files,images) is { } pair)rows.Add(pair);
        }
        else
        {
            var pending=LatestEvents(c,t,null).Where(x=>x.Choice==DuplicateDecision.Check).ToArray();
            var ids=pending.SelectMany(x=>new[]{x.First,x.Second}).ToHashSet(StringComparer.Ordinal);
            if(ids.Count==0){t.Commit();return rows;}
            var images=CurrentImages(c,t,ws,null,ids);
            foreach(var item in pending)
                if(ComparePair(ws.Find(item.First),ws.Find(item.Second),[item],
                        MatchingFiles(c,t,item.First,item.RevA,item.Second),images) is { Decision:DuplicateDecision.Check } pair)
                    rows.Add(pair);
        }
        if(token is not null)RequireLease(c,t,officer,session,token,reviewClock.GetUtcNow());
        t.Commit();return rows;
    }
    internal void SaveDuplicate(string officer,string session,string? token,DuplicatePair pair,DuplicateDecision choice)
    {
        using var c=Open();using var t=BeginStore(c);
        var ws=ReadWorkspace(c,t).Workspace;var now=reviewClock.GetUtcNow();
        if(token is not null)
        {
            var lease=RequireLease(c,t,officer,session,token,now);
            if(lease.Hold.ApplicantId!=pair.Left.Id || lease.Hold.Revision!=pair.Left.Revision)
                throw new UnauthorizedAccessException("Cặp hồ sơ không thuộc lượt đang giữ.");
        }
        var images=CurrentImages(c,t,ws,pair.Left.Id,new(StringComparer.Ordinal){pair.Left.Id,pair.Right.Id});
        var actual=ComparePair(ws.Find(pair.Left.Id),ws.Find(pair.Right.Id),LatestEvents(c,t,pair.Left.Id),
            MatchingFiles(c,t,pair.Left.Id,pair.Left.Revision,pair.Right.Id),images);
        if(actual is null || actual.Left.Revision!=pair.Left.Revision || actual.Right.Revision!=pair.Right.Revision ||
            actual.Shared!=pair.Shared || actual.EventId!=pair.EventId || actual.Decision==choice || (token is not null && actual.Decision==DuplicateDecision.Check) || (token is null && actual.Decision!=DuplicateDecision.Check))
            throw new InvalidOperationException("Cặp hồ sơ đã thay đổi. Cập nhật danh sách trước khi ghi.");
        if(token is not null)RequireLease(c,t,officer,session,token,reviewClock.GetUtcNow());
        var (a,b)=string.CompareOrdinal(actual.Left.Id,actual.Right.Id)<0?(actual.Left,actual.Right):(actual.Right,actual.Left);
        Execute(c,t,"INSERT INTO duplicate_checks(code_a,rev_a,code_b,rev_b,decision,officer,utc) VALUES($a,$x,$b,$y,$d,$o,$u)",
            ("$a",a.Id),("$x",a.Revision),("$b",b.Id),("$y",b.Revision),("$d",(int)choice),("$o",officer),("$u",now.ToUnixTimeSeconds()));
        t.Commit();
    }
}
