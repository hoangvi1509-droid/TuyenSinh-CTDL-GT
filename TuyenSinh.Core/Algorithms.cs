namespace TuyenSinh.Core;

public static class ApplicantAlgorithms
{
    public static int CompareId(Applicant a, Applicant b) => string.CompareOrdinal(a.Id, b.Id);
    /// <summary>Kết quả âm nếu a đứng trước b. Thứ tự: có đủ điểm trước; điểm xét tuyển giảm dần;
    /// bằng điểm thì môn đầu của tổ hợp (môn chính) cao hơn đứng trước; cuối cùng theo mã để kết quả xác định.</summary>
    public static int CompareScore(Applicant a, Applicant b)
    {
        int score = b.HasRankingScores.CompareTo(a.HasRankingScores); if (score != 0) return score;
        if (a.HasRankingScores) { score = b.Total.CompareTo(a.Total); if (score != 0) return score; score = b.Score1.CompareTo(a.Score1); if (score != 0) return score; }
        return CompareId(a, b);
    }
    /// <summary>Merge Sort ổn định; sao chép để không đổi danh sách tiếp nhận.</summary>
    public static Applicant[] MergeSort(IEnumerable<Applicant> source, Comparison<Applicant> compare)
        => MergeSortTraced(source, compare, null);
    internal static Applicant[] MergeSortTraced(IEnumerable<Applicant> source, Comparison<Applicant> compare, Action<string, Applicant[], int, int>? trace)
    {
        var copy = new List<Applicant>(source).ToArray(); var buffer = new Applicant[copy.Length];
        Sort(copy, buffer, 0, copy.Length, compare, trace); return copy;
    }
    private static void Sort(Applicant[] a, Applicant[] b, int lo, int hi, Comparison<Applicant> cmp, Action<string, Applicant[], int, int>? trace)
    {
        if (hi-lo < 2) return; int mid = lo+(hi-lo)/2;
        trace?.Invoke($"Chia tại {mid}", a, lo, hi);
        Sort(a,b,lo,mid,cmp,trace); Sort(a,b,mid,hi,cmp,trace);
        int i=lo,j=mid,k=lo;
        while(i<mid && j<hi) b[k++]=cmp(a[i],a[j])<=0?a[i++]:a[j++];
        while(i<mid) b[k++]=a[i++]; while(j<hi) b[k++]=a[j++];
        for(k=lo;k<hi;k++) a[k]=b[k];
        trace?.Invoke("Trộn hai nửa đã sắp xếp", a, lo, hi);
    }
    /// <summary>Tìm mã trên bản sao đã sắp theo mã tăng dần.</summary>
    public static Applicant? BinarySearch(Applicant[] sorted, string id)
        => BinarySearchTraced(sorted, id, null);
    internal static Applicant? BinarySearchTraced(Applicant[] sorted, string id, Action<int,int,int,int>? trace)
    {
        int lo=0,hi=sorted.Length-1; while(lo<=hi) { int mid=lo+(hi-lo)/2; int c=string.CompareOrdinal(sorted[mid].Id,id); trace?.Invoke(lo,mid,hi,c); if(c==0)return sorted[mid]; if(c<0)lo=mid+1;else hi=mid-1; } return null;
    }
    /// <summary>Thống kê số hồ sơ có tổng điểm trong khoảng đóng [min,max].</summary>
    public static int CountRange(Applicant[] ascending, decimal min, decimal max)
    {
        if(min>max)return 0;
        int Bound(decimal x,bool upper) { int lo=0,hi=ascending.Length; while(lo<hi){ int mid=lo+(hi-lo)/2; if(ascending[mid].Total<x || (upper && ascending[mid].Total==x))lo=mid+1;else hi=mid; }return lo; }
        return Bound(max,true)-Bound(min,false);
    }
}

/// <summary>Max-Heap theo điểm xét tuyển; hòa điểm thì so môn chính rồi đến mã (xem CompareScore).</summary>
public sealed class ScoreHeap
{
    private readonly List<Applicant> a = new();
    public int Count => a.Count;
    private static bool Better(Applicant x,Applicant y)=>ApplicantAlgorithms.CompareScore(x,y)<0;
    public void Push(Applicant value) => PushTraced(value, null);
    internal void PushTraced(Applicant value, Action<string, Applicant[]>? trace)
    {
        a.Add(value); int i=a.Count-1; if(trace is not null) trace("Thêm vào cuối mảng", a.ToArray());
        while(i>0){int p=(i-1)/2;if(!Better(a[i],a[p]))break;(a[i],a[p])=(a[p],a[i]);i=p;if(trace is not null) trace("Đổi chỗ với cha (vun lên)", a.ToArray());}
    }
    public Applicant? Pop() => PopTraced(null);
    internal Applicant? PopTraced(Action<string, Applicant[]>? trace)
    {
        if(a.Count==0)return null; var best=a[0];var last=a[^1];a.RemoveAt(a.Count-1);
        if(a.Count==0){if(trace is not null) trace($"Lấy {best.Id}, heap rỗng", a.ToArray());return best;}
        a[0]=last;if(trace is not null) trace($"Lấy {best.Id}; đưa phần tử cuối lên gốc", a.ToArray());
        int i=0;while(true){int l=2*i+1,r=l+1,b=i;if(l<a.Count&&Better(a[l],a[b]))b=l;if(r<a.Count&&Better(a[r],a[b]))b=r;if(b==i)break;(a[i],a[b])=(a[b],a[i]);i=b;if(trace is not null) trace("Đổi chỗ với con tốt hơn (vun xuống)", a.ToArray());}return best;
    }
}

/// <summary>Đồ thị trạng thái có hướng; BFS chỉ minh họa đường chuyển trạng thái hợp lệ.</summary>
public static class Workflow
{
    private static readonly bool[,] Edges = {
      {false,true,true,true}, {true,false,false,true}, {true,false,false,true}, {false,false,false,false}
    };
    public static bool CanMove(FileStatus from,FileStatus to) => Edges[(int)from,(int)to];
    public static List<FileStatus> Path(FileStatus from, FileStatus to) => PathTraced(from,to,null);
    internal static List<FileStatus> PathTraced(FileStatus from, FileStatus to, Action<string,int[],int[],int,int>? trace)
    {
        int[] prev=[-1,-1,-1,-1];int[] queue=new int[4];int h=0,t=0;int start=(int)from,end=(int)to;prev[start]=start;queue[t++]=start;
        trace?.Invoke("Đưa đỉnh bắt đầu vào FIFO", prev,queue,h,t);
        while(h<t){int u=queue[h++];trace?.Invoke($"Lấy {Labels.Status((FileStatus)u)} khỏi FIFO",prev,queue,h,t);for(int v=0;v<4;v++)if(Edges[u,v]&&prev[v]<0){prev[v]=u;queue[t++]=v;trace?.Invoke($"Phát hiện {Labels.Status((FileStatus)v)}; lưu đỉnh trước",prev,queue,h,t);}}
        var path=new List<FileStatus>(); if(prev[end]<0)return path;for(int u=end;;u=prev[u]){path.Add((FileStatus)u);if(u==start)break;}path.Reverse();return path;
    }
}
