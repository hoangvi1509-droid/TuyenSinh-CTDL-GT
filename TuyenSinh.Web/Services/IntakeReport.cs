using System.Security.Claims;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record IssueTotal(string Id,string Caption,int Count);
public sealed record ApplicationTotal(string Code,int Revision,FileStatus Status,int Reviews,int? LatestIssues);
public sealed record OutcomeTotal(FileStatus Status,int Count);

/// <summary>Only counts, field labels from the public catalog and application codes leave the aggregator.</summary>
public sealed record IntakeReport(Intake Intake,long Version,DateTimeOffset Generated,
    IReadOnlyList<OutcomeTotal> Outcomes,IReadOnlyList<ApplicationTotal> Applications,
    IReadOnlyList<IssueTotal> Issues,int Reviews,int Rechecks)
{
    public int UniqueReviewed=>Reviews-Rechecks;
    public int Total=>Applications.Count;
    public int Count(FileStatus status)=>Outcomes.Single(x=>x.Status==status).Count;
    public static IntakeReport Calculate(Intake intake,StoredWorkspace saved,DateTimeOffset now)
    {
        var files=saved.Workspace.All();
        var rounds=saved.Workspace.ReviewHistory();
        var statuses=new int[Enum.GetValues<FileStatus>().Length];
        var cases=new Dictionary<string,(int Count,int Latest)>(StringComparer.Ordinal);
        var totals=new Dictionary<string,IssueTotal>(StringComparer.Ordinal);
        foreach(var round in rounds)
        {
            int mismatches=0;
            foreach(var item in round.Items)
            {
                if(item.Matches)continue;
                mismatches++;
                // Never export free-form historical text, declarations, notes, or evidence.
                var definition=ReviewFields.Resolve(item.Field);
                var id=definition?.Id??"legacy";
                if(!totals.TryGetValue(id,out var prior))
                    prior=new(id,definition?.Caption??"Mục cũ chưa phân loại",0);
                totals[id]=prior with {Count=prior.Count+1};
            }
            cases.TryGetValue(round.ApplicantId,out var old);
            cases[round.ApplicantId]=(old.Count+1,mismatches);
        }
        var rows=new List<ApplicationTotal>(files.Count);
        foreach(var file in files)
        {
            statuses[(int)file.Status]++;
            bool seen=cases.TryGetValue(file.Id,out var stats);
            rows.Add(new(file.Id,file.Revision,file.Status,stats.Count,seen?stats.Latest:null));
        }
        var outcomes=Array.ConvertAll(Enum.GetValues<FileStatus>(),s=>new OutcomeTotal(s,statuses[(int)s]));
        var issues=totals.Values.ToList();
        issues.Sort((a,b)=>a.Count==b.Count?string.CompareOrdinal(a.Id,b.Id):b.Count.CompareTo(a.Count));
        return new(intake,saved.Version,now,outcomes,rows,issues,rounds.Count,rounds.Count-cases.Count);
    }
}

public sealed class IntakeReports(SqliteWorkspaceStore store,DemoAccounts accounts)
{
    public IntakeReport Read(ClaimsPrincipal actor)
    {
        accounts.RequireStaff(actor);
        accounts.RequireIntake(actor,store.IntakeId);
        return IntakeReport.Calculate(store.CurrentIntake(),store.LoadOrCreate(),DateTimeOffset.UtcNow);
    }

    public byte[] Export(ClaimsPrincipal actor,long expectedVersion,long expectedSchedule)
    {
        accounts.RequireAdmin(actor);
        var report=Read(actor);
        if(report.Version!=expectedVersion || report.Intake.Revision!=expectedSchedule)
            throw new InvalidOperationException("Dữ liệu đã thay đổi. Cập nhật thống kê rồi xuất lại.");
        var bytes=IntakeWorkbook.Create(report);
        accounts.RequireAdmin(actor);
        store.RecordExport(actor.Identity!.Name!,"Tạo báo cáo Excel",report.Version,report.Intake.Revision);
        return bytes;
    }
}
