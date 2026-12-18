using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TuyenSinh.Core;

namespace TuyenSinh.SqlSandbox;

public sealed record ImportResult(int Applications,int Queue,int Scores,int Reviews,int Audit,int MissingReviewSnapshots,bool Replayed);

/// <summary>Chỉ nhập bundle đọc từ SQLite fixture riêng sinh trong tiến trình này.</summary>
public static class FixtureImporter
{
    public const string PeriodCode = "IMPORT-DEMO";
    private static readonly DateTimeOffset FixtureTime = new(2026,1,1,0,0,0,TimeSpan.Zero);

    public static AdmissionWorkspace CreateFixture()
    {
        var ws=AdmissionWorkspace.Sample(42);
        // Có review revision 1 nhưng bản khai hiện hành revision 2.
        var corrected=ws.Find("HS005")!;
        ws.Edit(corrected with {Name="Thí sinh mẫu 005 chỉnh sửa"});
        AddForm(ws,"DEMO-FULL",false);
        AddForm(ws,"DEMO-HKI",true);
        // Chuẩn hóa timestamp CHỈ trên fixture mới để hash lặp lại được.
        var snapshot=new WorkspaceSnapshot(1,ws.All(),ws.Pending(),
            ws.Logs().Select(x=>x with {Time=FixtureTime.AddSeconds(x.Sequence)}).ToList(),
            ws.ReviewHistory().Select(x=>x with {Time=FixtureTime.AddSeconds(x.Sequence)}).ToList());
        return AdmissionWorkspace.Restore(JsonSerializer.Serialize(snapshot));
    }

    private static void AddForm(AdmissionWorkspace ws,string id,bool partial)
    {
        var form=Exam2026.Sample();form.Identity="CC-MAU-"+id;form.ExamNumber="SBD-MAU-"+id;
        var year=form.Years[2];year.Term1Marks[0]=8.1m;year.Term1Academic=year.Term1Conduct="Tốt";
        if(partial){year.Period=SchoolYear.FirstSemester;year.Academic=year.Conduct="";Array.Clear(year.Marks,0,year.Marks.Length);}
        else{year.Term2Marks[0]=8.7m;year.ReassessmentMarks[2]=9.1m;}
        var details=new RegistrationDetails("2008-01-01",year.School,"0900000001",RegistrationRules.NoPriority,form);
        var raw=new Applicant(id,"Thí sinh giả lập "+id,"Nhóm A",year.Marks[0]??0,year.Marks[1]??0,year.Marks[2]??0,false,Registration:details);
        var otp=new DemoPhoneVerification();
        var sms=otp.Issue("Demo@12345",id,details.Phone);
        if(!otp.Confirm(sms,id,details.Phone))throw new InvalidOperationException("OTP fixture thất bại.");
        ws.SubmitRegistration(raw,otp);
    }

    private static string Digest(AdmissionWorkspace ws)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ws.SnapshotJson())));

    internal sealed class InjectedFailure : Exception { }
    internal static async Task<ImportResult> ImportAsync(SandboxContext db,SourceBundle source,bool failBeforeCommit=false)
    {
        var ws=source.Workspace;
        var apps=ws.All();var queue=ws.Pending();var reviews=ws.ReviewHistory();var audit=ws.Logs();
        var hash=Digest(ws);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var old=await db.Batches.AsNoTracking().SingleOrDefaultAsync(b=>b.PeriodCode==PeriodCode);
        if(old is not null)
        {
            if(old.SourceSha256!=hash)throw new InvalidOperationException("Digest khác batch đã nhập; không ghi đè.");
            var replay=await ReconcileAsync(db,ws,true);await SqliteArchive.ReconcileAsync(db,source);await tx.CommitAsync();return replay;
        }
        if(await db.Periods.AnyAsync(p=>p.Code==PeriodCode))throw new InvalidOperationException("Đợt demo tồn tại nhưng không có batch hợp lệ.");
        db.Periods.Add(new(){Code=PeriodCode,Name="Đợt dữ liệu tổng hợp",NextSequence=queue.Length+1L});
        if(!await db.Subjects.AnyAsync())
            for(int i=0;i<Exam2026.Subjects.Length;i++)db.Subjects.Add(new(){Id=i+1,Name=Exam2026.Subjects[i]});
        foreach(var a in apps)db.Applications.Add(new(){PeriodCode=PeriodCode,Code=a.Id,State=a.Status.ToString()});
        await db.SaveChangesAsync();
        foreach(var a in apps)
        {
            db.Versions.Add(new(){PeriodCode=PeriodCode,Code=a.Id,Revision=a.Revision,Name=a.Name,SampleGroup=a.Group,
                Score1=a.Score1,Score2=a.Score2,Score3=a.Score3,HasRankingScores=a.HasRankingScores,HasDocuments=a.HasDocuments,HasDetailedForm=a.Registration?.Form2026 is not null});
            if(a.Registration?.Form2026 is not Exam2026 f)continue;
            for(int i=0;i<f.Years.Length;i++)
            {
                var y=f.Years[i];int grade=10+i;
                db.Years.Add(new(){PeriodCode=PeriodCode,Code=a.Id,Revision=a.Revision,Grade=grade,DeclaredSchool=y.School,
                    SchoolCode=y.SchoolCode,Region=y.Region,ProvinceCode=y.ProvinceCode,ReportingPeriod=y.Period,Academic=y.Academic,
                    Conduct=y.Conduct,Term1Academic=y.Term1Academic,Term1Conduct=y.Term1Conduct});
                foreach(var (term,marks) in Terms(y))
                    for(int j=0;j<marks.Length;j++)
                        db.Scores.Add(new(){PeriodCode=PeriodCode,Code=a.Id,Revision=a.Revision,Grade=grade,SubjectId=j+1,Term=term,Score=marks[j]});
            }
        }
        await db.SaveChangesAsync();
        // Set pointer only after the referenced revision exists.
        var shells=await db.Applications.Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        foreach(var row in shells)row.CurrentRevision=ws.Find(row.Code)!.Revision;
        for(int i=0;i<queue.Length;i++)
            db.Queue.Add(new(){PeriodCode=PeriodCode,Sequence=i+1L,Code=queue[i],Revision=ws.Find(queue[i])!.Revision,Active=true});
        foreach(var round in reviews)
        {
            db.Reviews.Add(new(){PeriodCode=PeriodCode,Sequence=round.Sequence,Code=round.ApplicantId,OriginalRevision=round.Revision,
                Outcome=round.Outcome.ToString(),OccurredAt=round.Time,Note=round.Note,HasVersionSnapshot=ws.Find(round.ApplicantId)!.Revision==round.Revision});
            for(int i=0;i<round.Items.Length;i++)
            {
                var item=round.Items[i];db.Checks.Add(new(){PeriodCode=PeriodCode,Sequence=round.Sequence,Ordinal=i+1,
                    Field=item.Field,Declared=item.Declared,Evidence=item.Evidence,Matches=item.Matches});
            }
        }
        foreach(var log in audit)db.Audit.Add(new(){PeriodCode=PeriodCode,Sequence=log.Sequence,Code=log.Id,OccurredAt=log.Time,Action=log.Action});
        var count=apps.Count(x=>x.Registration?.Form2026 is not null)*3*4*Exam2026.Subjects.Length;
        db.Batches.Add(new(){PeriodCode=PeriodCode,SourceSha256=hash,ApplicationCount=apps.Count,QueueCount=queue.Length,ScoreCount=count,ReviewCount=reviews.Count,AuditCount=audit.Count});
        await db.SaveChangesAsync();
        var result=await ReconcileAsync(db,ws,false);
        await SqliteArchive.InsertAsync(db,source);
        if(failBeforeCommit)throw new InjectedFailure();
        await tx.CommitAsync();return result;
    }

    private static (string Term,decimal?[] Values)[] Terms(SchoolYear y)=>
        [("FULL_YEAR",y.Marks),("HK1",y.Term1Marks),("HK2",y.Term2Marks),("REASSESSMENT",y.ReassessmentMarks)];

    private static void Require(bool passed,string reason)
    { if(!passed)throw new InvalidOperationException("Đối chiếu lỗi: "+reason); }

    public static async Task<ImportResult> ReconcileAsync(SandboxContext db,AdmissionWorkspace ws,bool replay)
    {
        var source=ws.All();var pending=ws.Pending();var rounds=ws.ReviewHistory();var logs=ws.Logs();
        var apps=await db.Applications.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        var versions=await db.Versions.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        var years=await db.Years.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        var scores=await db.Scores.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        var subjects=await db.Subjects.AsNoTracking().OrderBy(x=>x.Id).ToListAsync();
        Require(subjects.Select(x=>x.Name).SequenceEqual(Exam2026.Subjects),"danh mục môn");
        Require(apps.Count==source.Count && versions.Count==source.Count,"số hồ sơ/phiên bản hiện hành");
        int yearCount=0,scoreCount=0;
        foreach(var a in source)
        {
            var row=apps.Single(x=>x.Code==a.Id);var rev=versions.Single(x=>x.Code==a.Id);
            Require(row.State==a.Status.ToString() && row.CurrentRevision==a.Revision && rev.Revision==a.Revision,"state/revision");
            Require(rev.Name==a.Name && rev.SampleGroup==a.Group && rev.Score1==a.Score1 && rev.Score2==a.Score2 && rev.Score3==a.Score3
                && rev.HasRankingScores==a.HasRankingScores && rev.HasDocuments==a.HasDocuments && rev.HasDetailedForm==(a.Registration?.Form2026 is not null),"các trường phiên bản");
            if(a.Registration?.Form2026 is not Exam2026 f)continue;
            for(int i=0;i<f.Years.Length;i++)
            {
                var y=f.Years[i];int grade=10+i;yearCount++;
                var actual=years.Single(x=>x.Code==a.Id && x.Revision==a.Revision && x.Grade==grade);
                Require(actual.DeclaredSchool==y.School && actual.SchoolCode==y.SchoolCode && actual.Region==y.Region && actual.ProvinceCode==y.ProvinceCode &&
                    actual.ReportingPeriod==y.Period && actual.Academic==y.Academic && actual.Conduct==y.Conduct && actual.Term1Academic==y.Term1Academic && actual.Term1Conduct==y.Term1Conduct,"năm học/kỳ");
                foreach(var (term,marks) in Terms(y))
                    for(int j=0;j<marks.Length;j++)
                    {
                        int subject=j+1;var score=scores.Single(x=>x.Code==a.Id && x.Revision==a.Revision && x.Grade==grade && x.Term==term && x.SubjectId==subject);
                        Require(score.Score==marks[j],"điểm (kể cả NULL)");scoreCount++;
                    }
            }
        }
        Require(years.Count==yearCount && scores.Count==scoreCount,"số năm/điểm");
        var queue=await db.Queue.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).OrderBy(x=>x.Sequence).ToListAsync();
        Require(queue.Count==pending.Length && queue.Select(x=>x.Code).SequenceEqual(pending),"thứ tự FIFO");
        for(int i=0;i<queue.Count;i++)Require(queue[i].Sequence==i+1 && queue[i].Active && queue[i].Revision==ws.Find(queue[i].Code)!.Revision,"sequence/revision hàng chờ");
        Require((await db.Periods.AsNoTracking().SingleAsync(x=>x.Code==PeriodCode)).NextSequence==queue.Count+1,"next sequence");
        var reviews=await db.Reviews.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        var checks=await db.Checks.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        Require(reviews.Count==rounds.Count && checks.Count==rounds.Sum(x=>x.Items.Length),"số round/item");
        int missing=0;
        foreach(var round in rounds)
        {
            var row=reviews.Single(x=>x.Sequence==round.Sequence);bool present=ws.Find(round.ApplicantId)!.Revision==round.Revision;
            Require(row.Code==round.ApplicantId && row.OriginalRevision==round.Revision && row.OccurredAt==round.Time &&
                row.Outcome==round.Outcome.ToString() && row.Note==round.Note && row.HasVersionSnapshot==present,"review history");
            if(!present)missing++;
            for(int i=0;i<round.Items.Length;i++)
            {
                var x=round.Items[i];var y=checks.Single(c=>c.Sequence==round.Sequence && c.Ordinal==i+1);
                Require(x.Field==y.Field && x.Declared==y.Declared && x.Evidence==y.Evidence && x.Matches==y.Matches,"review item");
            }
        }
        var audit=await db.Audit.AsNoTracking().Where(x=>x.PeriodCode==PeriodCode).ToListAsync();
        Require(audit.Count==logs.Count,"số audit");
        foreach(var lw in logs)
        {
            var row=audit.Single(x=>x.Sequence==lw.Sequence);
            Require(row.Code==lw.Id && row.OccurredAt==lw.Time && row.Action==lw.Action,"audit history");
        }
        var batch=await db.Batches.AsNoTracking().SingleAsync(x=>x.PeriodCode==PeriodCode);
        Require(batch.SourceSha256==Digest(ws) && batch.ApplicationCount==apps.Count && batch.QueueCount==queue.Count
            && batch.ScoreCount==scores.Count && batch.ReviewCount==reviews.Count && batch.AuditCount==audit.Count,"manifest");
        return new(apps.Count,queue.Count,scores.Count,reviews.Count,audit.Count,missing,replay);
    }
}
