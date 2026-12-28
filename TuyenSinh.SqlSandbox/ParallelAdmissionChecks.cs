using System.Diagnostics;
using Microsoft.Data.SqlClient;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

internal static class ParallelAdmissionChecks
{
    private static void Check(bool condition)
    {
        if(!condition)throw new InvalidOperationException("Đối chiếu lỗi: tải đồng thời, phiên, biên nhận hoặc hàng chờ.");
    }

    internal static async Task RunAsync(string target)
    {
        var store=SqliteWorkspaceStore.ForSqlServer(target);
        var accounts=new DemoAccounts();
        var portal=new CandidateWorkspace(store,accounts);
        long version=store.Save(new AdmissionWorkspace(),store.LoadOrCreate().Version,true);
        const int clients=12,reads=5;
        var requests=new List<(System.Security.Claims.ClaimsPrincipal User,Applicant Form,DemoPhoneVerification Otp,Guid Key)>();
        for(int index=0;index<clients;index++)
        {
            var own=store.CreateCandidateAccess("0900000001").Identity;
            var user=accounts.OpenCandidateSession(own)!;
            var f=Exam2026.Sample();f.Identity="CC-MAU-LOAD"+index;
            var y=f.Years[2];
            var form=new Applicant(own.ApplicantId,"Thí sinh thử "+index,"Nhóm A",y.Marks[0]!.Value,y.Marks[1]!.Value,y.Marks[2]!.Value,false,
                Registration:new("2008-01-01",y.School,own.Phone,RegistrationRules.NoPriority,f));
            var otp=new DemoPhoneVerification();
            Check(otp.Confirm(otp.Issue("Demo@12345",own.ApplicantId,own.Phone),own.ApplicantId,own.Phone));
            requests.Add((user,form,otp,Guid.NewGuid()));
        }
        var signal=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var writes=requests.Append(requests[0]).Select(async client=>{
            await signal.Task;
            long now=Stopwatch.GetTimestamp();
            var result=portal.Submit(client.User,version,client.Form,client.Otp,requestId:client.Key,firstSubmission:true);
            Check(result.Applicant?.Id==client.Form.Id && result.Receipt?.Revision==1);
            return (client.User,Id:client.Form.Id,Receipt:result.Receipt!.Code,Position:result.QueuePosition!.Value,
                Elapsed:Stopwatch.GetElapsedTime(now).TotalMilliseconds);
        }).ToArray();
        var wall=Stopwatch.StartNew();
        signal.SetResult(true);
        var results=await Task.WhenAll(writes);
        wall.Stop();
        Check(results[0].Receipt==results[^1].Receipt);
        var logins=results.Take(clients).OrderBy(x=>x.Position).ToList();
        version+=clients;
        Check(logins.Select(x=>x.Position).SequenceEqual(Enumerable.Range(1,clients)) &&
            logins.Select(x=>x.Receipt).SequenceEqual(logins.Select(x=>x.Receipt).OrderBy(x=>x,StringComparer.Ordinal)));
        var elapsed=results.Select(x=>x.Elapsed).Order().ToArray();
        Console.WriteLine(FormattableString.Invariant($"V8.1: SQL concurrent submissions={results.Length} receipts={clients} p50_ms={elapsed[elapsed.Length/2]:F1} p95_ms={elapsed[(int)Math.Ceiling(.95*elapsed.Length)-1]:F1} wall_ms={wall.ElapsedMilliseconds} one replay + FIFO: PASS"));
        Check(logins.Select(x=>x.Receipt).Distinct().Count()==clients);
        void Read(int index)
        {
            var client=logins[index];
            var current=portal.Load(client.User);
            Check(current.Version==version && current.Applicant?.Id==client.Id && current.Receipt?.Code==client.Receipt &&
                current.QueuePosition==index+1 && current.Rounds.Count==0);
        }

        // Hold a shared lock on another physical connection. A regression to Exclusive
        // in the candidate read path would time out here even on a single-core runner.
        await using(var db=new SqlConnection(target))
        {
            await db.OpenAsync();
            using var tx=db.BeginTransaction();
            using var cmd=db.CreateCommand();cmd.Transaction=tx;
            cmd.CommandText="""
                DECLARE @result int;
                EXEC @result=sys.sp_getapplock @Resource=N'TuyenSinhWebDemo.v1',@LockMode='Shared',
                    @LockOwner='Transaction',@LockTimeout=5000,@DbPrincipal='public';
                SELECT @result;
                """;
            Check((int)(await cmd.ExecuteScalarAsync())!>=0);
            Read(0);
            tx.Commit();
        }

        var times=new double[clients*reads];
        var start=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var jobs=Enumerable.Range(0,clients).Select(async i=>
        {
            await start.Task;
            for(int k=0;k<reads;k++)
            {
                long now=Stopwatch.GetTimestamp();
                Read(i);
                times[i*reads+k]=Stopwatch.GetElapsedTime(now).TotalMilliseconds;
                await Task.Yield();
            }
        }).ToArray();
        var timer=Stopwatch.StartNew();
        start.SetResult(true);
        await Task.WhenAll(jobs);
        timer.Stop();
        Array.Sort(times);
        double Percentile(double p)=>times[(int)Math.Ceiling(p*times.Length)-1];
        var after=store.LoadOrCreate();
        Check(after.Version==version && after.Workspace.CheckInvariant() && after.Workspace.Pending().SequenceEqual(logins.Select(x=>x.Id)));
        Console.WriteLine(FormattableString.Invariant($"V6.7: SQL concurrent sessions={clients} reads={times.Length} p50_ms={Percentile(.5):F1} p95_ms={Percentile(.95):F1} wall_ms={timer.ElapsedMilliseconds} scoped receipts + FIFO: PASS"));
    }
}
