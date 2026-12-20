using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;
internal static class DetailedWorkflowChecks
{
    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset now=new(2026,1,1,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>now;
        public void Advance(TimeSpan value)=>now+=value;
    }
    private static void Require(bool ok,string reason)
    {if(!ok)throw new InvalidOperationException("Đối chiếu lỗi: detailed "+reason);}
    private static async Task Reject<T>(Func<Task> action) where T:Exception
    {try{await action();}catch(T){return;}Require(false,"expected "+typeof(T).Name);}
    private static Applicant Form(string code,string phone,bool partial=false)
    {
        var f=Exam2026.Sample();f.Identity="CC-MAU-"+code;f.ExamNumber="SBD-MAU-"+code;
        var y=f.Years[2];y.Term1Marks[0]=8.1m;y.Term1Academic=y.Term1Conduct="Tốt";
        if(partial){y.Period=SchoolYear.FirstSemester;y.Academic=y.Conduct="";Array.Clear(y.Marks);}
        return new(code,"Thí sinh mẫu "+code,"Nhóm A",y.Marks[0]??0,y.Marks[1]??0,y.Marks[2]??0,false,
            Registration:new("2008-01-01",y.School,phone,RegistrationRules.NoPriority,f));
    }
    private static DemoPhoneVerification Otp(Applicant a,Clock clock)
    {
        var otp=new DemoPhoneVerification(clock);var code=otp.Issue("Demo@12345",a.Id,a.Registration!.Phone);
        Require(otp.Confirm(code,a.Id,a.Registration.Phone),"OTP fixture");return otp;
    }
    private static ReviewDocuments Evidence(Applicant a,bool mismatch=false)
    {
        var d=a.Registration!;var f=d.Form2026!;
        var e=new ExtendedEvidence{TranscriptName=mismatch?"Tên mẫu khác":a.Name,TranscriptBirth=d.BirthDate,TranscriptSex=f.Sex,
            TranscriptBirthplace=f.Birthplace,TranscriptEthnicity=f.Ethnicity,Years=f.Years.Select(y=>y.Copy()).ToArray()};
        return new(new(a.Id,a.Name,d.BirthDate,d.School,a.Score1,a.Score2,a.Score3),null,e);
    }
    internal static async Task RunAsync(Func<SandboxContext> open,SourceBundle source)
    {
        string p=NativeWorkflow.DetailPeriod;var clock=new Clock();var accounts=new DemoAccounts(clock);
        var service=new NativeWorkflow(open,accounts,clock);
        await using(var db=open()){db.Periods.Add(new(){Code=p,Name="Phiếu chi tiết demo"});await db.SaveChangesAsync();}
        var a=Form("DEMO-DETAIL-A","0900000001");var b=Form("DEMO-DETAIL-B","0900000002",true);
        ClaimsPrincipal Candidate(Applicant x)=>accounts.OpenCandidateSession(new(x.Id,x.Registration!.Phone))!;
        var ca=Candidate(a);var cb=Candidate(b);var staff=accounts.SignIn("canbo","CanBo!Demo22")!;
        var draft=await service.SaveDraftAsync(ca,a,0,3,null);
        Require((await service.LoadDraftAsync(ca))?.Step==3 && await service.LoadDraftAsync(cb) is null,"draft isolation");
        await Reject<UnauthorizedAccessException>(()=>service.SaveDraftAsync(cb,a,0,3,null));
        var next=await service.SaveDraftAsync(ca,a,0,4,draft.Version);
        await Reject<WorkflowConflict>(()=>service.SaveDraftAsync(ca,a,0,5,draft.Version));
        await Reject<InvalidOperationException>(()=>service.SubmitDetailedAsync(ca,a,new DemoPhoneVerification(clock),draftTag:next.Version));
        await Reject<InvalidOperationException>(()=>service.SubmitDetailedAsync(ca,a,Otp(b,clock),draftTag:next.Version));
        await Reject<NativeWorkflow.InjectedFailure>(()=>service.SubmitDetailedAsync(ca,a,Otp(a,clock),draftTag:next.Version,injectFailure:true));
        Require((await service.LoadDraftAsync(ca))?.Step==4,"rollback preserves draft");
        await using(var db=open())Require(!await db.Applications.AnyAsync(x=>x.PeriodCode==p),"rollback no app");
        var initial=await service.SubmitDetailedAsync(ca,a,Otp(a,clock),draftTag:next.Version);
        Require(await service.LoadDraftAsync(ca) is null,"submit atomically removes draft");
        await service.SubmitDetailedAsync(cb,b,Otp(b,clock));
        await Reject<WorkflowConflict>(()=>service.SubmitDetailedAsync(ca,a,Otp(a,clock),initial));
        Console.WriteLine("PASS detailed candidate session, draft CAS, OTP binding, submit rollback and atomic draft removal");

        byte[] bytes=Encoding.ASCII.GetBytes("%PDF-1.4\n% simulated document");
        async Task<Guid> UploadTranscript(ClaimsPrincipal actor,int revision)
        {
            Guid first=Guid.Empty;
            foreach(var kind in SqliteWorkspaceStore.Kinds.Take(4))
            {
                var id=await service.UploadAsync(actor,revision,kind,"demo.pdf",bytes);
                if(first==Guid.Empty)first=id;
            }
            return first;
        }
        await Reject<ArgumentException>(()=>service.UploadAsync(ca,1,"Bìa học bạ","bad.pdf",[1,2]));
        var doc=await UploadTranscript(ca,1);var other=await UploadTranscript(cb,1);
        var own=await service.ReadOwnDocumentAsync(ca,1,doc);
        Require(own is not null && own.Content.SequenceEqual(bytes) && own.Sha256==Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) &&
            await service.ReadOwnDocumentAsync(cb,1,doc) is null,"document bytes/hash and scope");
        var t=await service.ClaimAsync(staff,p);Require(t.Code==a.Id,"detail FIFO");
        await Reject<WorkflowConflict>(()=>service.UploadAsync(ca,1,"Bìa học bạ","demo.pdf",bytes));
        Require(await service.ReadHeldDocumentAsync(staff,t,other) is null && await service.ReadHeldDocumentAsync(staff,t,doc) is not null,"held document scope");
        await Reject<WorkflowConflict>(()=>service.SaveOcrAsync(staff,t,other,1,"mẫu","tsv"));
        await service.SaveOcrAsync(staff,t,doc,1,"OCR mẫu","TSV mẫu");
        await Reject<NativeWorkflow.InjectedFailure>(()=>service.CompleteAsync(staff,t,"rollback",true,Evidence(a,true)));
        Require(await service.CompleteAsync(staff,t,"sai họ tên",evidence:Evidence(a,true))==FileStatus.NeedsCorrection,"review mismatch");
        byte[] rv;
        await using(var db=open())rv=(await db.Applications.SingleAsync(x=>x.PeriodCode==p && x.Code==a.Id)).RowVersion;
        await Reject<WorkflowConflict>(()=>service.SubmitDetailedAsync(ca,a,Otp(a,clock),initial));
        await service.SubmitDetailedAsync(ca,a,Otp(a,clock),rv);
        var t2=await service.ClaimAsync(staff,p);Require(t2.Code==b.Id && t2.Revision==1,"partial before corrected");
        Require(await service.CompleteAsync(staff,t2,evidence:Evidence(b))==FileStatus.NeedsCorrection,"partial year not verified");
        var t3=await service.ClaimAsync(staff,p);Require(t3.Code==a.Id && t3.Revision==2,"corrected tail");
        await Reject<WorkflowConflict>(()=>service.CompleteAsync(staff,t3,evidence:Evidence(a)));
        await service.ReleaseAsync(staff,t3);
        await UploadTranscript(ca,2);
        t3=await service.ClaimAsync(staff,p);
        Require(await service.CompleteAsync(staff,t3,evidence:Evidence(a))==FileStatus.Verified,"full matching evidence");
        await using(var db=open())
        {
            Require(await db.NativeForms.CountAsync(x=>x.PeriodCode==p)==3 && await db.Scores.CountAsync(x=>x.PeriodCode==p)==360,"all revision snapshots and 360 scores");
            Require(await db.Scores.AnyAsync(x=>x.PeriodCode==p && x.Code==b.Id && x.Grade==12 && x.Term=="FULL_YEAR" && x.Score==null)
                && await db.Scores.AnyAsync(x=>x.PeriodCode==p && x.Code==b.Id && x.Grade==12 && x.Term=="HK1" && x.Score==8.1m),"NULL versus HK1");
            Require(await db.Versions.AnyAsync(x=>x.PeriodCode==p && x.Code==b.Id && !x.HasRankingScores),"partial not rankable");
            Require(await db.NativeDocuments.CountAsync(x=>x.PeriodCode==p)==12 &&
                await db.NativeOcrRows.CountAsync(x=>x.PeriodCode==p && x.Revision==1 && x.Id==doc)==1,"old evidence/OCR preserved");
            var results=await db.WorkflowResults.Where(x=>x.PeriodCode==p).OrderBy(x=>x.Sequence).ToListAsync();
            Require(results.Count==3 && results[0].Outcome=="NeedsCorrection" && results[2].Outcome=="Verified" &&
                results.All(x=>x.EvidenceJson is not null && JsonSerializer.Deserialize<ReviewDocuments>(x.EvidenceJson) is not null),"evidence snapshot and outcomes");
            Require(!await db.Queue.AnyAsync(x=>x.PeriodCode==p && x.Active),"all reviewed");
            await FixtureImporter.ReconcileAsync(db,source.Workspace,true);await SqliteArchive.ReconcileAsync(db,source);
        }
        var renewed=await service.SaveDraftAsync(cb,b,1,2,null);
        clock.Advance(TimeSpan.FromHours(25));cb=Candidate(b);
        Require(await service.LoadDraftAsync(cb) is null,"expired draft");
        await Reject<WorkflowConflict>(()=>service.SaveDraftAsync(cb,b,1,3,renewed.Version));
        await service.SaveDraftAsync(cb,b,1,3,null);
        Console.WriteLine("PASS detailed 3-year scores, partial year, BLOB/OCR scope, evidence rollback, immutable revision, FIFO and expiry");
    }
}
