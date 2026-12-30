using System.Data.Common;
using System.Security.Claims;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record ChoiceView(AdmissionPlan Plan,StudyChoices Choices,int Revision,Eligibility Eligibility,bool CanEdit);
public sealed record SelectionRun(long StoreVersion,DateTimeOffset At,AdmissionPlan Plan,SimulationResult Result);

public sealed partial class SqliteWorkspaceStore
{
    // Tables are scoped by the same per-intake namespace as workspace and review_activity.
    // Scores are stored as integer hundredths for identical comparisons on both providers.
    private void EnsureSelection(DbConnection c,DbTransaction t)
    {
        Execute(c,t,sqlServer?"""
            IF OBJECT_ID(N'dbo.selection_rules',N'U') IS NULL
             CREATE TABLE dbo.selection_rules(id int PRIMARY KEY CHECK(id=1),version bigint NOT NULL,
                min_total int NOT NULL CHECK(min_total BETWEEN 0 AND 3000),
                min_subject int NOT NULL CHECK(min_subject BETWEEN 0 AND 1000),locked int NOT NULL CHECK(locked IN (0,1)));
            IF OBJECT_ID(N'dbo.selection_tracks',N'U') IS NULL
             CREATE TABLE dbo.selection_tracks(code nvarchar(16) PRIMARY KEY,title nvarchar(100) NOT NULL,
                seats int NOT NULL CHECK(seats BETWEEN 0 AND 10000),floor_points int NOT NULL CHECK(floor_points BETWEEN 0 AND 3000));
            IF OBJECT_ID(N'dbo.selection_choices',N'U') IS NULL
             CREATE TABLE dbo.selection_choices(applicant_id nvarchar(64) PRIMARY KEY,revision int NOT NULL,
                version bigint NOT NULL,nv1 nvarchar(16) NOT NULL,nv2 nvarchar(16) NOT NULL,nv3 nvarchar(16) NOT NULL);
            """:"""
            CREATE TABLE IF NOT EXISTS selection_rules(id INTEGER PRIMARY KEY CHECK(id=1),version INTEGER NOT NULL,
                min_total INTEGER NOT NULL CHECK(min_total BETWEEN 0 AND 3000),
                min_subject INTEGER NOT NULL CHECK(min_subject BETWEEN 0 AND 1000),locked INTEGER NOT NULL CHECK(locked IN (0,1)));
            CREATE TABLE IF NOT EXISTS selection_tracks(code TEXT PRIMARY KEY,title TEXT NOT NULL,
                seats INTEGER NOT NULL CHECK(seats BETWEEN 0 AND 10000),floor_points INTEGER NOT NULL CHECK(floor_points BETWEEN 0 AND 3000));
            CREATE TABLE IF NOT EXISTS selection_choices(applicant_id TEXT PRIMARY KEY,revision INTEGER NOT NULL,
                version INTEGER NOT NULL,nv1 TEXT NOT NULL,nv2 TEXT NOT NULL,nv3 TEXT NOT NULL);
            """);
    }

    private static AdmissionPlan ReadPlan(DbConnection c,DbTransaction t)
    {
        long version=0;
        var criteria=new AdmissionCriteria(0,0);
        bool locked=true;
        using(var cmd=Command(c,t,"SELECT version,min_total,min_subject,locked FROM selection_rules WHERE id=1"))
        using(var r=cmd.ExecuteReader())
            if(r.Read())
            {
                version=r.GetInt64(0);
                criteria=new(r.GetInt32(1)/100m,r.GetInt32(2)/100m);
                locked=r.GetInt32(3)==1;
            }
        var tracks=new List<StudyTrack>();
        using(var cmd=Command(c,t,"SELECT code,title,seats,floor_points FROM selection_tracks ORDER BY code"))
        using(var r=cmd.ExecuteReader())
            while(r.Read())tracks.Add(new(r.GetString(0),r.GetString(1),r.GetInt32(2),r.GetInt32(3)/100m));
        return new(version,criteria,locked,tracks.ToArray());
    }

    public AdmissionPlan StaffPlan(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        var code=StaffCode(actor,accounts);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrantForOfficer(c,t,code);
        var plan=ReadPlan(c,t);
        t.Commit();
        return plan;
    }

    public AdmissionPlan SavePlan(ClaimsPrincipal actor,DemoAccounts accounts,AdmissionPlan proposed)
    {
        accounts.RequireIntake(actor,IntakeId);
        accounts.RequireAdmin(actor);
        proposed.Validate();
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        BeforePublication(c,t);
        var prior=ReadPlan(c,t);
        if(prior.Version!=proposed.Version)throw new InvalidOperationException("Cấu hình đã đổi. Tải lại trước khi lưu.");
        foreach(var old in prior.Tracks)
            if(!proposed.Tracks.Any(x=>x.Code==old.Code && x.Title==old.Title))
                throw new InvalidOperationException("Giữ mã và tên ngành đã lưu. Đặt chỉ tiêu bằng 0 để dừng nhận.");
        long next=checked(prior.Version+1);
        Execute(c,t,"DELETE FROM selection_rules; DELETE FROM selection_tracks;");
        Execute(c,t,"INSERT INTO selection_rules(id,version,min_total,min_subject,locked) VALUES(1,$v,$a,$b,$l)",
            ("$v",next),("$a",(int)(proposed.Criteria.MinimumTotal*100)),("$b",(int)(proposed.Criteria.MinimumSubject*100)),("$l",proposed.Locked?1:0));
        foreach(var track in proposed.Tracks)
            Execute(c,t,"INSERT INTO selection_tracks(code,title,seats,floor_points) VALUES($k,$n,$s,$p)",
                ("$k",track.Code),("$n",track.Title),("$s",track.Seats),("$p",(int)(track.Floor*100)));
        AuditIntake(c,t,IntakeId,actor.Identity!.Name!,"Cấu hình xét tuyển mẫu",
            $"Bản {next} · {proposed.Tracks.Length} ngành · {proposed.Tracks.Sum(x=>x.Seats)} chỗ · {(proposed.Locked?"Khóa":"Mở")} nguyện vọng");
        var saved=ReadPlan(c,t);
        t.Commit();
        return saved;
    }

    private static List<StudyChoices> ReadChoices(DbConnection c,DbTransaction t,string? applicant=null)
    {
        string query="SELECT applicant_id,revision,version,nv1,nv2,nv3 FROM selection_choices";
        using var cmd=applicant is null?Command(c,t,query):Command(c,t,query+" WHERE applicant_id=$i",("$i",applicant));
        using var r=cmd.ExecuteReader();
        var entries=new List<StudyChoices>();
        while(r.Read())
        {
            var codes=new List<string>();
            for(int i=3;i<=5;i++)if(r.GetString(i).Length>0)codes.Add(r.GetString(i));
            entries.Add(new(r.GetString(0),r.GetInt32(1),r.GetInt64(2),codes.ToArray()));
        }
        return entries;
    }

    private ChoiceView ChoiceState(DbConnection c,DbTransaction t,CandidateIdentity own)
    {
        RequireGrant(c,t,own);
        var file=ReadWorkspace(c,t).Workspace.Find(own.ApplicantId)??throw new InvalidOperationException("Cần nộp phiếu trước.");
        var plan=ReadPlan(c,t);
        var options=ReadChoices(c,t,own.ApplicantId).SingleOrDefault()??new StudyChoices(own.ApplicantId,file.Revision,0,[]);
        bool open;
        using(var cmd=Command(c,t,"SELECT id,title,opens,closes,enabled,revision FROM admission_intakes WHERE id=$i",("$i",IntakeId)))
        using(var r=cmd.ExecuteReader())open=r.Read() && ReadIntake(r).Accepts(reviewClock.GetUtcNow());
        return new(plan,options,file.Revision,plan.Criteria.Evaluate(file),open && !plan.Locked && file.Status!=FileStatus.Archived);
    }

    public ChoiceView MyChoices(ClaimsPrincipal actor,DemoAccounts accounts)
    {
        accounts.RequireIntake(actor,IntakeId);
        var own=accounts.RequireCandidate(actor);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var view=ChoiceState(c,t,own);
        t.Commit();
        accounts.RequireCandidate(actor);
        return view;
    }

    public ChoiceView SaveChoices(ClaimsPrincipal actor,DemoAccounts accounts,long planVersion,int revision,long choicesVersion,string[] codes)
    {
        accounts.RequireIntake(actor,IntakeId);
        var own=accounts.RequireCandidate(actor);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c);
        var view=ChoiceState(c,t,own);
        if(view.Plan.Version!=planVersion || view.Choices.Version!=choicesVersion || view.Revision!=revision)
            throw new InvalidOperationException("Phiếu, nguyện vọng hoặc cấu hình đã đổi. Tải lại trước khi lưu.");
        if(!view.CanEdit)throw new InvalidOperationException("Đã khóa nguyện vọng hoặc ngoài thời gian nhận phiếu.");
        view.Plan.CheckChoices(codes);
        Execute(c,t,"DELETE FROM selection_choices WHERE applicant_id=$i",("$i",own.ApplicantId));
        Execute(c,t,"INSERT INTO selection_choices(applicant_id,revision,version,nv1,nv2,nv3) VALUES($i,$r,$v,$a,$b,$d)",
            ("$i",own.ApplicantId),("$r",revision),("$v",checked(choicesVersion+1)),("$a",codes.ElementAtOrDefault(0)??""),
            ("$b",codes.ElementAtOrDefault(1)??""),("$d",codes.ElementAtOrDefault(2)??""));
        // No second deserialization of the entire workspace while holding the writer lock.
        RequireWindow(c,t);
        var result=view with { Choices=ReadChoices(c,t,own.ApplicantId).Single() };
        accounts.RequireCandidate(actor);
        t.Commit();
        return result;
    }

    public SelectionRun SimulateSelection(ClaimsPrincipal actor,DemoAccounts accounts,long expectedPlan)
    {
        var code=StaffCode(actor,accounts);
        EnsureReady();
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        RequireGrantForOfficer(c,t,code);
        var plan=ReadPlan(c,t);
        if(plan.Version==0 || plan.Version!=expectedPlan)
            throw new InvalidOperationException("Cần tải lại cấu hình đã lưu trước khi chạy.");
        var saved=ReadWorkspace(c,t);
        var options=ReadChoices(c,t);
        var at=reviewClock.GetUtcNow();
        t.Commit();
        var result=AdmissionSimulation.Run(plan,saved.Workspace.All(),options);
        accounts.RequireStaff(actor);
        accounts.RequireIntake(actor,IntakeId);
        return new(saved.Version,at,plan,result);
    }
}
