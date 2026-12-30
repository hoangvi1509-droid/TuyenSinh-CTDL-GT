using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record ApprovalPolicy(string Lead,long Revision);
public sealed record ProposalRow(string Ticket,string Code,int Revision,string Officer,long Created);
public sealed record ReviewBoard(ApprovalPolicy Policy,bool IsLead,List<ProposalRow> Rows);
public sealed record BasisMark(string Field,long File,int Page);
public sealed record FirstOpinion(ReviewDocuments? Evidence,string Note,bool Practice,BasisMark[] Marks,long LastFile);
public sealed record LeadPreview(ProposalRow Row,Applicant File,ReviewRound Round,BasisMark[] Marks,long Version,bool NewDocuments);

public sealed partial class SqliteWorkspaceStore
{
    private void EnsureApproval(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.review_policy',N'U') IS NULL
                CREATE TABLE dbo.review_policy(id int NOT NULL PRIMARY KEY,leader nvarchar(64) NOT NULL,revision bigint NOT NULL);
            IF OBJECT_ID(N'dbo.review_opinions',N'U') IS NULL
                CREATE TABLE dbo.review_opinions(ticket nvarchar(32) PRIMARY KEY,applicant_id nvarchar(64) NOT NULL,
                    revision int NOT NULL,officer nvarchar(64) NOT NULL,created_ms bigint NOT NULL,proposal nvarchar(max) NOT NULL,
                    phase int NOT NULL,decider nvarchar(64) NOT NULL,commentary nvarchar(500) NOT NULL,closed_ms bigint NOT NULL,final_seq bigint NOT NULL);
            """:"""
            CREATE TABLE IF NOT EXISTS review_policy(id INTEGER PRIMARY KEY,leader TEXT NOT NULL,revision INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS review_opinions(ticket TEXT PRIMARY KEY,applicant_id TEXT NOT NULL,
                revision INTEGER NOT NULL,officer TEXT NOT NULL,created_ms INTEGER NOT NULL,proposal TEXT NOT NULL,
                phase INTEGER NOT NULL,decider TEXT NOT NULL,commentary TEXT NOT NULL,closed_ms INTEGER NOT NULL,final_seq INTEGER NOT NULL);
            """);
    }

    private static ApprovalPolicy Policy(DbConnection c,DbTransaction t)
    {
        using var q=Command(c,t,"SELECT leader,revision FROM review_policy WHERE id=1");
        using var r=q.ExecuteReader();
        return r.Read()?new(r.GetString(0),r.GetInt64(1)):new("",0);
    }
    private static List<ProposalRow> Proposals(DbConnection c,DbTransaction t)
    {
        using var q=Command(c,t,"SELECT ticket,applicant_id,revision,officer,created_ms FROM review_opinions WHERE phase=0 ORDER BY created_ms,ticket");
        using var r=q.ExecuteReader();
        List<ProposalRow> list=[];
        while(r.Read())list.Add(new(r.GetString(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetInt64(4)));
        return list;
    }
    private static string ReturnNote(DbConnection c,DbTransaction t,string id,int revision)
    {
        using var q=Command(c,t,"SELECT phase,commentary FROM review_opinions WHERE applicant_id=$i AND revision=$r ORDER BY created_ms DESC,ticket DESC",
            ("$i",id),("$r",revision));
        using var reader=q.ExecuteReader();
        return reader.Read() && reader.GetInt32(0)==2?reader.GetString(1):"";
    }
    private static long LastUpload(DbConnection c,DbTransaction t,string id,int revision)
    {
        using var q=Command(c,t,"SELECT MAX(id) FROM documents WHERE applicant_id=$i AND revision=$r",("$i",id),("$r",revision));
        var result=q.ExecuteScalar();return result is null or DBNull?0:Convert.ToInt64(result);
    }

    public ReviewBoard Board(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        string officer=StaffCode(actor,accounts);
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrantForOfficer(c,t,officer);
        var p=Policy(c,t);var list=p.Lead==officer?Proposals(c,t):new List<ProposalRow>();
        t.Commit();return new(p,p.Lead==officer,list);
    }
    public void ConfigureLead(ClaimsPrincipal actor,DemoAccounts accounts,ApprovalPolicy expected,string next)
    {
        accounts.RequireIntake(actor,IntakeId);accounts.RequireAdmin(actor);
        using var c=Open();using var t=BeginStore(c);
        if(Policy(c,t)!=expected)throw new InvalidOperationException("Quy trình đã thay đổi. Cập nhật rồi chọn lại.");
        if(next==expected.Lead)throw new InvalidOperationException("Chọn cấu hình khác với hiện tại.");
        if(next!="")
        {
            if(next!="admin" && !DemoAccounts.OfficerName(next) && (accounts.PersonalOnly || next is not ("canbo" or "canbo2")))
                throw new ArgumentException("Chọn một tài khoản còn quyền trong đợt.");
            RequireGrantForOfficer(c,t,next);
        }
        var pending=Proposals(c,t);
        if(pending.Count!=0 && (next=="" || pending.Any(x=>x.Officer==next)))
            throw new InvalidOperationException("Còn đề xuất đang chờ. Chọn trưởng ban khác người lập hoặc xử lý hết trước khi tắt.");
        if(Leases(c,t).Any(x=>x.Hold.Until>reviewClock.GetUtcNow()))
            throw new InvalidOperationException("Đang có cán bộ giữ hồ sơ. Hoàn tất hoặc nhả trước khi đổi quy trình.");
        Execute(c,t,"DELETE FROM review_policy; DELETE FROM review_waiters;");
        Execute(c,t,"INSERT INTO review_policy(id,leader,revision) VALUES(1,$l,$v)",("$l",next),("$v",checked(expected.Revision+1)));
        AuditIntake(c,t,IntakeId,actor.Identity!.Name!,"Đổi quy trình duyệt",next==""?"Một cấp":"Trưởng ban · "+next);
        t.Commit();
    }

    private StaffReviewResult Propose(DbConnection c,DbTransaction t,Lease lease,StoredWorkspace original,Applicant result,
        ReviewRound draft,bool practice,IReadOnlyList<ReviewBasis>? pins,DateTimeOffset now)
    {
        if(Policy(c,t).Lead==lease.Hold.Officer || Proposals(c,t).Any(row=>row.Code==result.Id))
            throw new InvalidOperationException("Không thể chuyển đề xuất trùng hoặc tự duyệt.");
        if(pins is {Count:>0})SaveBasis(c,t,draft,pins,validateOnly:true);
        var data=new FirstOpinion(result.Evidence,draft.Note,practice,
            pins?.Select(x=>new BasisMark(x.FieldId,x.FileId,x.Page)).ToArray()??[],
            LastUpload(c,t,result.Id,result.Revision));
        Execute(c,t,"""
            INSERT INTO review_opinions(ticket,applicant_id,revision,officer,created_ms,proposal,phase,decider,commentary,closed_ms,final_seq)
            VALUES($k,$i,$r,$o,$m,$j,0,'','',0,0)
            """,("$k",Guid.NewGuid().ToString("N")),("$i",result.Id),("$r",result.Revision),("$o",lease.Hold.Officer),
            ("$m",now.ToUnixTimeMilliseconds()),("$j",JsonSerializer.Serialize(data)));
        Activity(c,t,lease.Hold,"Chuyển trưởng ban duyệt",now);RemoveLease(c,t,lease);
        t.Commit();
        notices.Changed(IntakeId,result.Id);
        return new(original,original.Workspace.Find(result.Id)!){AwaitingLead=true};
    }

    private (LeadPreview View,AdmissionWorkspace Proposed,FirstOpinion Data) PreviewCore(DbConnection c,DbTransaction t,string officer,string ticket)
    {
        RequireGrantForOfficer(c,t,officer);
        if(Policy(c,t).Lead!=officer)throw new UnauthorizedAccessException("Chỉ trưởng ban đã chọn được duyệt.");
        var row=Proposals(c,t).SingleOrDefault(x=>x.Ticket==ticket)??throw new InvalidOperationException("Đề xuất đã xử lý hoặc không còn tồn tại.");
        if(row.Officer==officer)throw new UnauthorizedAccessException("Không được tự duyệt.");
        using var q=Command(c,t,"SELECT proposal FROM review_opinions WHERE ticket=$k",("$k",ticket));
        var data=JsonSerializer.Deserialize<FirstOpinion>((string)q.ExecuteScalar()!)??throw new InvalidOperationException("Thiếu dữ liệu.");
        var saved=ReadWorkspace(c,t);var ws=saved.Workspace;var file=ws.Find(row.Code);
        if(file is null || file.Revision!=row.Revision || file.Status!=FileStatus.Pending)
            throw new InvalidOperationException("Phiếu không còn ở phiên bản đã thẩm định.");
        var changed=data.LastFile!=LastUpload(c,t,file.Id,file.Revision);
        ws.ReviewAssigned(file.Id,data.Evidence,data.Note);
        return (new(row,file,ws.ReviewHistory(file.Id)[^1],data.Marks,saved.Version,changed),ws,data);
    }
    public LeadPreview OpenProposal(ClaimsPrincipal actor,DemoAccounts accounts,string ticket)
    {
        var officer=StaffCode(actor,accounts);
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var preview=PreviewCore(c,t,officer,ticket).View;t.Commit();return preview;
    }
    public void DecideProposal(ClaimsPrincipal actor,DemoAccounts accounts,string ticket,bool approve,string message)
    {
        var officer=StaffCode(actor,accounts);message=Explanation(message);
        using var c=Open();using var t=BeginStore(c);
        var (view,ws,data)=PreviewCore(c,t,officer,ticket);
        var a=view.File;var now=reviewClock.GetUtcNow();var row=view.Row;
        var reviewer=new ReviewHold(a.Id,a.Revision,row.Officer,now);
        if(approve)
        {
            if(view.NewDocuments)throw new InvalidOperationException("Có tệp mới. Trả cán bộ kiểm tra lại trước khi duyệt.");
            if(data.Practice)RequirePracticePack(c,t,a);
            List<ReviewBasis> pins=[];
            foreach(var mark in data.Marks)
            {
                using var q=Command(c,t,$"SELECT {Metadata} FROM documents WHERE id=$i AND applicant_id=$a",("$i",mark.File),("$a",a.Id));
                using var reader=q.ExecuteReader();
                if(!reader.Read())throw new InvalidOperationException("Thiếu tệp căn cứ.");
                pins.Add(new(mark.Field,Info(reader),mark.Page));
            }
            if(pins.Count>0)SaveBasis(c,t,view.Round,pins);
            if(!ws.CheckInvariant())throw new InvalidOperationException("Dữ liệu không còn nhất quán.");
            string snapshot=ws.SnapshotJson();_=AdmissionWorkspace.Restore(snapshot);
            using var cmd=Command(c,t,"UPDATE workspace SET version=version+1,snapshot=$s WHERE id=1 AND version=$v",
                ("$s",snapshot),("$v",view.Version));
            if(cmd.ExecuteNonQuery()!=1)throw new InvalidOperationException("Dữ liệu đã thay đổi.");
            if(sqlServer)WriteRelational(c,t,ws,false);
            FinishAppeal(c,t,view.Round,now);
            Activity(c,t,reviewer,"Ghi kết quả: "+Labels.Status(view.Round.Outcome),now);
        }
        using var close=Command(c,t,"UPDATE review_opinions SET phase=$p,commentary=$m,decider=$o,closed_ms=$u,final_seq=$s WHERE ticket=$k AND phase=0",
            ("$p",approve?1:2),("$m",message),("$o",officer),("$u",now.ToUnixTimeMilliseconds()),("$s",approve?view.Round.Sequence:0L),("$k",ticket));
        if(close.ExecuteNonQuery()!=1)throw new InvalidOperationException("Đề xuất đã được xử lý.");
        Activity(c,t,reviewer with {Officer=officer},approve?"Trưởng ban duyệt":"Trả thẩm định lại",now);
        t.Commit();
        notices.Changed(IntakeId,a.Id);
    }
}
