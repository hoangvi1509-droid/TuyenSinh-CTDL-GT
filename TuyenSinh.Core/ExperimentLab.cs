using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace TuyenSinh.Core;

public enum ExperimentScenario { Random, Ascending, Descending, EqualScores }
public sealed record ExperimentOptions(int Size = 1000, int Queries = 200, int Repeats = 5, int Seed = 42,
    ExperimentScenario Scenario = ExperimentScenario.Random);
public sealed record ExperimentRow(string Category, string Algorithm, double SetupMs, double RunMs,
    long Comparisons, int Hits, bool Correct, double[] SamplesMs, double[] SetupSamplesMs);
public sealed record ExperimentReport(ExperimentOptions Options, ExperimentRow[] Rows, string Runtime, DateTimeOffset MeasuredAt);

/// <summary>Hai giải thuật bổ sung chỉ dùng cho thực nghiệm; không thay đổi thứ tự hồ sơ nghiệp vụ.</summary>
public static class ExperimentSort
{
    /// <summary>Quick Sort ba vùng, pivot giữa; đệ quy phần nhỏ, lặp phần lớn.</summary>
    public static Applicant[] Quick(IEnumerable<Applicant> source, Comparison<Applicant> compare)
    {
        var a = new List<Applicant>(source).ToArray();
        Sort(0, a.Length - 1); return a;
        void Sort(int lo, int hi)
        {
            while (lo < hi)
            {
                Applicant pivot = a[lo + (hi-lo)/2];
                int lt=lo, i=lo, gt=hi;
                while(i<=gt)
                {
                    int c=compare(a[i],pivot);
                    if(c<0){(a[lt],a[i])=(a[i],a[lt]);lt++;i++;}
                    else if(c>0){(a[i],a[gt])=(a[gt],a[i]);gt--;}
                    else i++;
                }
                if(lt-lo<hi-gt){Sort(lo,lt-1);lo=gt+1;}
                else{Sort(gt+1,hi);hi=lt-1;}
            }
        }
    }
    /// <summary>Heap Sort: xây heap chứa phần tử đứng sau theo comparator tại gốc.</summary>
    public static Applicant[] Heap(IEnumerable<Applicant> source, Comparison<Applicant> compare)
    {
        var a = new List<Applicant>(source).ToArray();
        for(int i=a.Length/2-1;i>=0;i--) Sift(i,a.Length);
        for(int end=a.Length-1;end>0;end--){(a[0],a[end])=(a[end],a[0]);Sift(0,end);}
        return a;
        void Sift(int root,int count)
        {
            while(root<count/2)
            {
                int child=root*2+1;
                if(child+1<count && compare(a[child],a[child+1])<0)child++;
                if(compare(a[root],a[child])>=0)return;
                (a[root],a[child])=(a[child],a[root]);root=child;
            }
        }
    }
}

/// <summary>Thực nghiệm độc lập, không dùng workspace hoặc dữ liệu người dùng.</summary>
public static class ExperimentLab
{
    public static Applicant[] Generate(ExperimentOptions o)
    {
        Validate(o);
        var random=new Random(o.Seed);var data=new Applicant[o.Size];
        for(int i=0;i<data.Length;i++)
        {
            decimal s=o.Scenario==ExperimentScenario.EqualScores?8m:random.Next(0,101)/10m;
            data[i]=new Applicant($"LAB{i:D6}", $"Hồ sơ mẫu {i+1}",Labels.Groups[i%Labels.Groups.Length],s,s,s,true,FileStatus.Verified);
        }
        // Trộn Fisher–Yates; các mã không nhất thiết cùng thứ tự với điểm.
        for(int i=data.Length-1;i>0;i--){int j=random.Next(i+1);(data[i],data[j])=(data[j],data[i]);}
        if(o.Scenario==ExperimentScenario.Ascending)
            return ApplicantAlgorithms.MergeSort(data,(a,b)=>ApplicantAlgorithms.CompareScore(b,a));
        if(o.Scenario==ExperimentScenario.Descending)
            return ApplicantAlgorithms.MergeSort(data,ApplicantAlgorithms.CompareScore);
        return data;
    }
    public static void Validate(ExperimentOptions o)
    {
        if(o.Size<1||o.Size>20000)throw new ArgumentOutOfRangeException(nameof(o.Size),"Số hồ sơ từ 1 đến 20.000.");
        if(o.Queries<1||o.Queries>500)throw new ArgumentOutOfRangeException(nameof(o.Queries),"Số truy vấn từ 1 đến 500.");
        if(o.Repeats<3||o.Repeats>7||o.Repeats%2==0)throw new ArgumentOutOfRangeException(nameof(o.Repeats),"Chọn 3, 5 hoặc 7 lượt.");
        if(!Enum.IsDefined(o.Scenario))throw new ArgumentOutOfRangeException(nameof(o.Scenario));
    }
    private static Applicant[] Sort(int kind,Applicant[] data,Comparison<Applicant> cmp)=>kind switch
    {0=>ApplicantAlgorithms.MergeSort(data,cmp),1=>ExperimentSort.Quick(data,cmp),2=>ExperimentSort.Heap(data,cmp),_=>throw new ArgumentOutOfRangeException(nameof(kind))};
    private static readonly string[] SortNames=["Merge Sort","Quick Sort","Heap Sort"];
    private static readonly string[] SearchNames=["Linear Search","Binary Search","Hash Table"];
    private static double Median(double[] values)
    {
        var a=(double[])values.Clone();
        for(int i=1;i<a.Length;i++){double x=a[i];int j=i-1;while(j>=0&&a[j]>x){a[j+1]=a[j];j--;}a[j+1]=x;}
        return a[a.Length/2];
    }
    private static double Elapsed(long start)=>Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    private static bool ValidSort(Applicant[] result,Applicant[] original)
    {
        if(result.Length!=original.Length)return false;
        var byId=new Applicant[original.Length];var seen=new bool[original.Length];
        foreach(var a in original)byId[int.Parse(a.Id.AsSpan(3),CultureInfo.InvariantCulture)]=a;
        for(int i=0;i<result.Length;i++)
        {
            var a=result[i];int id=int.Parse(a.Id.AsSpan(3),CultureInfo.InvariantCulture);
            if(id<0||id>=seen.Length||seen[id]||!ReferenceEquals(a,byId[id]))return false;
            seen[id]=true;if(i>0&&ApplicantAlgorithms.CompareScore(result[i-1],a)>0)return false;
        }
        return true;
    }
    private sealed record SearchIndex(Applicant[] Data,IdIndex? Hash);
    private static SearchIndex Prepare(int kind,Applicant[] source)
    {
        if(kind==1)return new(ApplicantAlgorithms.MergeSort(source,ApplicantAlgorithms.CompareId),null);
        if(kind==2){var hash=new IdIndex();var list=new ApplicantList();foreach(var a in source)hash.Add(a.Id,list.Add(a));return new(source,hash);}
        return new(source,null);
    }
    private static Applicant? Find(int kind,SearchIndex index,string key,Action? count=null)
    {
        if(kind==1)return count is null?ApplicantAlgorithms.BinarySearch(index.Data,key):ApplicantAlgorithms.BinarySearchTraced(index.Data,key,(_,_,_,_)=>count());
        if(kind==2)return (count is null?index.Hash!.Find(key):index.Hash!.FindTraced(key,(_,_)=>count()))?.Value;
        foreach(var a in index.Data){count?.Invoke();if(string.CompareOrdinal(a.Id,key)==0)return a;}return null;
    }
    public static ExperimentReport Run(ExperimentOptions o)
    {
        var data=Generate(o);var rows=new List<ExperimentRow>();
        var keys=new string[o.Queries];var expected=new Applicant?[o.Queries];var rng=new Random(unchecked(o.Seed+1));
        for(int i=0;i<keys.Length;i++)
        {
            if(i%2==0){var a=data[rng.Next(data.Length)];keys[i]=a.Id;expected[i]=a;}
            else keys[i]=$"MISS{i:D6}";
        }
        var sortTimes=new double[3][];var searchTimes=new double[3][];var setupTimes=new double[3][];
        var sortCounts=new long[3];var searchCounts=new long[3];var hits=new int[3];
        var sortOk=new bool[3];var searchOk=new bool[3];
        for(int k=0;k<3;k++)
        {
            sortTimes[k]=new double[o.Repeats];searchTimes[k]=new double[o.Repeats];setupTimes[k]=new double[o.Repeats];
            // Chạy làm nóng đồng thời đếm phép so sánh, ngoài phần đo thời gian.
            int kind=k;long comparisons=0;
            var sorted=Sort(kind,data,(a,b)=>{comparisons++;return ApplicantAlgorithms.CompareScore(a,b);});
            sortCounts[k]=comparisons;sortOk[k]=ValidSort(sorted,data);
            var index=Prepare(kind,data);comparisons=0;bool ok=true;int h=0;
            foreach(var (key,pos) in Enumerate(keys))
            {var result=Find(kind,index,key,()=>comparisons++);if(result is not null)h++;if(!ReferenceEquals(result,expected[pos]))ok=false;}
            searchCounts[k]=comparisons;hits[k]=h;searchOk[k]=ok;
            // Làm nóng đúng đường dẫn không thu thập phép so sánh.
            _=Sort(kind,data,ApplicantAlgorithms.CompareScore);
            foreach(var key in keys)_=Find(kind,index,key);
        }
        // Luân phiên thứ tự để giảm thiên lệch do thứ tự đo; không ép GC giữa các lượt.
        for(int r=0;r<o.Repeats;r++)for(int offset=0;offset<3;offset++)
        {
            int k=(r+offset)%3;long t=Stopwatch.GetTimestamp();
            var sorted=Sort(k,data,ApplicantAlgorithms.CompareScore);sortTimes[k][r]=Elapsed(t);
            sortOk[k]&=ValidSort(sorted,data);
            t=Stopwatch.GetTimestamp();var index=Prepare(k,data);setupTimes[k][r]=k==0?0:Elapsed(t);
            var results=new Applicant?[keys.Length];t=Stopwatch.GetTimestamp();
            for(int i=0;i<keys.Length;i++)results[i]=Find(k,index,keys[i]);
            searchTimes[k][r]=Elapsed(t);
            for(int i=0;i<keys.Length;i++)searchOk[k]&=ReferenceEquals(results[i],expected[i]);
        }
        for(int k=0;k<3;k++)rows.Add(new("Sắp xếp",SortNames[k],0,Median(sortTimes[k]),sortCounts[k],0,sortOk[k],sortTimes[k],new double[o.Repeats]));
        for(int k=0;k<3;k++)rows.Add(new("Tìm kiếm",SearchNames[k],Median(setupTimes[k]),Median(searchTimes[k]),searchCounts[k],hits[k],searchOk[k],searchTimes[k],setupTimes[k]));
        return new(o,rows.ToArray(),System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription+" / "+System.Runtime.InteropServices.RuntimeInformation.OSDescription,DateTimeOffset.UtcNow);
    }
    private static IEnumerable<(string Key,int Position)> Enumerate(string[] keys)
    {for(int i=0;i<keys.Length;i++)yield return (keys[i],i);}
    public static string Csv(ExperimentReport report)
    {
        static string Q(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
        static string F(double v)=>v.ToString("R",CultureInfo.InvariantCulture);
        var b=new StringBuilder("category,algorithm,n,queries,repeats,seed,scenario,trial,setup_ms,run_ms,median_setup_ms,median_run_ms,comparisons,hits,correct,measured_utc,runtime\r\n");
        foreach(var row in report.Rows)for(int i=0;i<report.Options.Repeats;i++)
        {
            var o=report.Options;
            b.AppendLine(FormattableString.Invariant($"{Q(row.Category)},{Q(row.Algorithm)},{o.Size},{(row.Category=="Tìm kiếm"?o.Queries:0)},{o.Repeats},{o.Seed},{o.Scenario},{i+1},{F(row.SetupSamplesMs[i])},{F(row.SamplesMs[i])},{F(row.SetupMs)},{F(row.RunMs)},{row.Comparisons},{row.Hits},{row.Correct},{report.MeasuredAt:O},{Q(report.Runtime)}"));
        }
        return b.ToString();
    }
}
