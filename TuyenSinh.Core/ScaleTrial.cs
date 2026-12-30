using System.Diagnostics;

namespace TuyenSinh.Core;

public sealed record TrialTimes(int Size,long SeedMs,long CheckMs,long LookupsMs,long SortMs,int Pending,int Matched);

/// <summary>Reproducible synthetic records only. No database or application session is passed to Run.</summary>
public static class ScaleTrial
{
    public const int Queries=10000;
    public const int Completed=40;
    public static string Code(int number)=>"LOAD-"+number.ToString("D6",System.Globalization.CultureInfo.InvariantCulture);
    public static AdmissionWorkspace Create(int size,CancellationToken token=default)
    {
        if(size is not (10000 or 50000 or 100000))throw new ArgumentOutOfRangeException(nameof(size));
        var ws=new AdmissionWorkspace();
        for(int i=1;i<=size;i++)
        {
            if((i-1)%512==0)token.ThrowIfCancellationRequested();
            ws.Add(new(Code(i),$"Thí sinh mẫu {i:D6}","Nhóm A",6+i%5,7,8,i%7!=0));
        }
        for(int i=0;i<Completed;i++)ws.ReviewNext();
        return ws;
    }
    public static TrialTimes Run(int size,CancellationToken token=default)
    {
        var clock=Stopwatch.StartNew();
        var ws=Create(size,token);long build=clock.ElapsedMilliseconds;
        token.ThrowIfCancellationRequested();clock.Restart();
        var waiting=ws.Pending();
        if(!ws.CheckInvariant()||waiting.Length!=size-Completed||ws.ReviewHistory().Count!=Completed)
            throw new InvalidDataException("Số hồ sơ hoặc lịch sử không khớp.");
        for(int i=0;i<waiting.Length;i++)
            if(waiting[i]!=Code(i+1+Completed))throw new InvalidDataException("Sai thứ tự FIFO.");
        long check=clock.ElapsedMilliseconds;
        var random=new Random(2026);
        var queries=new string[Queries];
        for(int i=0;i<Queries;i++)queries[i]=Code(random.Next(1,size+1));
        token.ThrowIfCancellationRequested();clock.Restart();
        int found=0;
        foreach(var key in queries)if(ws.Find(key)?.Id==key)found++;
        long lookup=clock.ElapsedMilliseconds;
        token.ThrowIfCancellationRequested();var all=ws.All();clock.Restart();
        var sorted=ApplicantAlgorithms.MergeSort(all,ApplicantAlgorithms.CompareScore);
        long sort=clock.ElapsedMilliseconds;
        if(found!=Queries||sorted.Length!=size)throw new InvalidDataException("Mất hồ sơ.");
        for(int i=1;i<sorted.Length;i++)
            if(ApplicantAlgorithms.CompareScore(sorted[i-1],sorted[i])>0)throw new InvalidDataException("Sai thứ tự điểm.");
        return new(size,build,check,lookup,sort,waiting.Length,found);
    }
}
