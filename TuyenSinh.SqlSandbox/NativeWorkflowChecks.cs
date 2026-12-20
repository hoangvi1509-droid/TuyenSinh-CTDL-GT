using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

internal static class NativeWorkflowChecks
{
    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset now=new(2026,1,1,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>now;
        public void Advance(TimeSpan elapsed)=>now+=elapsed;
    }
    private static void Require(bool ok,string label)
    {if(!ok)throw new InvalidOperationException("Đối chiếu lỗi: workflow "+label);}
    private static async Task Reject<T>(Func<Task> operation) where T:Exception
    {
        try{await operation();}catch(T){return;}
        Require(false,"expected "+typeof(T).Name);
    }
    private static async Task<WorkflowTicket?> Race(NativeWorkflow service,ClaimsPrincipal actor,string period)
    {
        try{return await service.ClaimAsync(actor,period);}catch(WorkflowConflict){return null;}
    }
    internal static async Task RunAsync(Func<SandboxContext> open,SourceBundle source)
    {
        string p=NativeWorkflow.FirstPeriod,p2=NativeWorkflow.SecondPeriod;
        var clock=new Clock();var accounts=new DemoAccounts(clock);
        var one=accounts.SignIn("canbo","CanBo!Demo22")!;
        var two=accounts.SignIn("canbo2","CanBo2!Demo22")!;
        var otherSession=accounts.SignIn("canbo","CanBo!Demo22")!;
        var candidate=accounts.OpenCandidateSession(new("DEMO-A","0900000001"))!;
        var admin=accounts.SignIn("admin","QuanTri!Demo22")!;
        var service=new NativeWorkflow(open,accounts,clock);
        await using(var db=open())
        {
            db.Periods.AddRange(new AdmissionPeriod{Code=p,Name="Native demo A"},new AdmissionPeriod{Code=p2,Name="Native demo B"});
            await db.SaveChangesAsync();
        }
        var a=new Applicant("DEMO-A","Mẫu A","Nhóm A",7,8,9,false);
        var b=new Applicant("DEMO-B","Mẫu B","Nhóm A",8,8,8,true);
        var initial=await service.SubmitAsync(one,p,a);
        await service.SubmitAsync(two,p,b);
        await Reject<WorkflowConflict>(()=>service.SubmitAsync(one,p,a));
        await Reject<WorkflowConflict>(()=>service.SubmitAsync(one,p,a,initial));
        await Reject<UnauthorizedAccessException>(()=>service.SubmitAsync(candidate,p,a));
        await Reject<UnauthorizedAccessException>(()=>service.ClaimAsync(admin,p));
        await Reject<UnauthorizedAccessException>(()=>service.ClaimAsync(one,FixtureImporter.PeriodCode));
        await Reject<UnauthorizedAccessException>(()=>service.SubmitAsync(one,p2,a));
        await service.SubmitAsync(two,p2,a);
        var isolated=await service.ClaimAsync(two,p2);
        Require(isolated.Sequence==1 && isolated.Code==a.Id,"independent period");
        await service.ReleaseAsync(two,isolated);
        Console.WriteLine("PASS workflow intake, duplicate/pending correction deny and demo authorization");

        // Different DbContexts and two concurrent requests, not two calls on the same EF connection.
        var attempts=await Task.WhenAll(Task.Run(()=>Race(service,one,p)),Task.Run(()=>Race(service,two,p)));
        Require(attempts.Count(x=>x is not null)==1,"exactly one simultaneous claim");
        var first=attempts[0]??attempts[1]!;
        var winner=attempts[0] is not null?one:two;
        var loser=attempts[0] is not null?two:one;
        Require(first.Code==a.Id && first.Sequence==1,"strict FIFO");
        await Reject<WorkflowConflict>(()=>service.ClaimAsync(loser,p));
        await Reject<WorkflowConflict>(()=>service.CompleteAsync(loser,first));
        var secondLogin=accounts.SignIn(winner.Identity!.Name!,winner==one?"CanBo!Demo22":"CanBo2!Demo22")!;
        await Reject<WorkflowConflict>(()=>service.RenewAsync(secondLogin,first));
        await Reject<WorkflowConflict>(()=>service.ReleaseAsync(winner,first with {Token=new string('0',64)}));
        clock.Advance(TimeSpan.FromMinutes(1));
        first=await service.RenewAsync(winner,first);
        clock.Advance(TimeSpan.FromMinutes(1));
        await Reject<WorkflowConflict>(()=>service.ClaimAsync(loser,p));
        clock.Advance(TimeSpan.FromMinutes(2));
        await Reject<WorkflowConflict>(()=>service.CompleteAsync(winner,first));
        var ticket=await service.ClaimAsync(loser,p);
        Require(ticket.Sequence==first.Sequence && ticket.Token!=first.Token,"expire returns SAME head");
        await Reject<WorkflowConflict>(()=>service.ReleaseAsync(winner,first));
        await service.ReleaseAsync(loser,ticket);
        ticket=await service.ClaimAsync(one,p);
        Require(ticket.Code==a.Id,"release keeps FIFO head");
        accounts.Revoke(otherSession);
        await Reject<UnauthorizedAccessException>(()=>service.ClaimAsync(otherSession,p));
        Console.WriteLine("PASS two concurrent SQL claims: one winner; strict FIFO, renew, expire, release, wrong session/token");
        
        int eventCount;
        await using(var db=open())eventCount=await db.WorkflowEvents.CountAsync();
        await Reject<NativeWorkflow.InjectedFailure>(()=>service.CompleteAsync(one,ticket,"rollback demo",true));
        await using(var db=open())
        {
            Require(await db.WorkflowEvents.CountAsync()==eventCount && !await db.WorkflowResults.AnyAsync(),"rollback audit/result");
            Require(await db.Queue.AnyAsync(x=>x.PeriodCode==p && x.Sequence==1 && x.Active),"rollback queue");
            Require(await db.Leases.AnyAsync(x=>x.PeriodCode==p && x.Sequence==1),"rollback lease");
            Require((await db.Applications.SingleAsync(x=>x.PeriodCode==p && x.Code==a.Id)).State=="Pending","rollback state");
        }
        Require(await service.CompleteAsync(one,ticket,"thiếu giấy tờ mẫu")==FileStatus.NeedsCorrection,"Core correction decision");
        await Reject<WorkflowConflict>(()=>service.CompleteAsync(one,ticket));
        await Reject<WorkflowConflict>(()=>service.SubmitAsync(one,p,a with {HasDocuments=true},initial));
        byte[] current;
        await using(var db=open())current=(await db.Applications.SingleAsync(x=>x.PeriodCode==p && x.Code==a.Id)).RowVersion;
        await service.SubmitAsync(one,p,a with {HasDocuments=true},current);
        var t2=await service.ClaimAsync(two,p);
        Require(t2.Code==b.Id && t2.Sequence==2,"corrected revision goes to tail");
        Require(await service.CompleteAsync(two,t2)==FileStatus.Verified,"Core verify decision");
        var t3=await service.ClaimAsync(one,p);
        Require(t3.Code==a.Id && t3.Sequence==3 && t3.Revision==2,"new revision FIFO");
        Require(await service.CompleteAsync(one,t3)==FileStatus.Verified,"corrected result");
        await Reject<WorkflowConflict>(()=>service.ClaimAsync(one,p));
        await using(var db=open())
        {
            var rows=await db.WorkflowResults.Where(x=>x.PeriodCode==p).OrderBy(x=>x.Sequence).ToListAsync();
            Require(rows.Count==3 && rows[0].Outcome=="NeedsCorrection" && rows[1].Outcome=="Verified" && rows[2].Outcome=="Verified","result history");
            Require(rows.All(x=>System.Text.Json.JsonSerializer.Deserialize<CheckItem[]>(x.ItemsJson)?.Length==1),"Core check item snapshot");
            var versions=await db.Versions.Where(x=>x.PeriodCode==p && x.Code==a.Id).OrderBy(x=>x.Revision).ToListAsync();
            Require(versions.Count==2 && !versions[0].HasDocuments && versions[1].HasDocuments,"immutable prior version");
            Require(!await db.Queue.AnyAsync(x=>x.PeriodCode==p && x.Active) && !await db.Leases.AnyAsync(x=>x.PeriodCode==p),"no dangling queue/lease");
            Require(await db.WorkflowEvents.CountAsync(x=>x.PeriodCode==p && x.Action=="COMPLETE")==3,"one audit for each result");
            Require(await db.WorkflowEvents.CountAsync(x=>x.PeriodCode==p && x.Action=="EXPIRE")==1,"expiry journal");
            Require(await db.Queue.AnyAsync(x=>x.PeriodCode==p2 && x.Active),"other period unaffected");
            await FixtureImporter.ReconcileAsync(db,source.Workspace,true);
            await SqliteArchive.ReconcileAsync(db,source);
        }
        Console.WriteLine("PASS native SQL atomic review rollback, stale revision, requeue tail, immutable history, RC2 archive unchanged");
    }
}
