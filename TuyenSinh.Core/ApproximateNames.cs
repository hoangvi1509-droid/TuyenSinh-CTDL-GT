namespace TuyenSinh.Core;

public sealed record NameMatch(Applicant File, int Edits, bool FullName);

/// <summary>Search Vietnamese names at word boundaries. No match implies an identity decision.</summary>
public static class ApproximateNames
{
    private static string Key(string s) => string.Join(' ',s.Split((char[]?)null,
        StringSplitOptions.RemoveEmptyEntries).Select(DuplicateScreening.Fold).Where(w=>w.Length>0));

    public static List<NameMatch> Search(IEnumerable<Applicant> files,string query)
    {
        var result=new List<NameMatch>();
        if(string.IsNullOrWhiteSpace(query)||query.Length>100)return result;
        string q=Key(query);
        if(q.Length==0)return result;
        int limit=q.Length<4?0:q.Length<9?1:2;
        foreach(var a in files)
        {
            string name=Key(a.Name);
            int best=limit+1;
            for(int i=0;i<name.Length && best!=0;i++)
            {
                if(i>0 && name[i-1]!=' ')continue;
                if(name.Length-i<q.Length-limit)break;
                var prefix=name.AsSpan(i,Math.Min(name.Length-i,q.Length+limit));
                best=Math.Min(best,PrefixDistance(q,prefix));
            }
            if(best<=limit)result.Add(new(a,best,name==q));
        }
        result.Sort((a,b)=>{
            int c=a.Edits.CompareTo(b.Edits);
            if(c==0)c=b.FullName.CompareTo(a.FullName);
            if(c==0)c=string.CompareOrdinal(a.File.Name,b.File.Name);
            return c==0?string.CompareOrdinal(a.File.Id,b.File.Id):c;
        });
        return result;
    }

    // Optimal string alignment. Row i-2 is needed for a transposition of neighbours.
    private static int PrefixDistance(string q,ReadOnlySpan<char> candidate)
    {
        int width=candidate.Length+1;
        int[] older=new int[width],prev=new int[width],row=new int[width];
        for(int j=0;j<width;j++)prev[j]=j;
        for(int i=1;i<=q.Length;i++)
        {
            row[0]=i;
            for(int j=1;j<width;j++)
            {
                int d=Math.Min(prev[j]+1,row[j-1]+1);
                d=Math.Min(d,prev[j-1]+(q[i-1]==candidate[j-1]?0:1));
                if(i>1 && j>1 && q[i-1]==candidate[j-2] && q[i-2]==candidate[j-1])
                    d=Math.Min(d,older[j-2]+1);
                row[j]=d;
            }
            (older,prev,row)=(prev,row,older);
        }
        return prev.Min();
    }
}
