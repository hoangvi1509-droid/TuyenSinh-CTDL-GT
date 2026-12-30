using System.Data.Common;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed partial class SqliteWorkspaceStore
{
    private sealed record IndexedImage(long Id,string Kind,DocumentImage Image);

    // Read the intake's current images once, even if several referrals concern the same file.
    // Put the held file first so a PDF-only application needs no image comparison.
    private static Dictionary<string,List<IndexedImage>> CurrentImages(DbConnection c,DbTransaction t,
        AdmissionWorkspace ws,string? held,HashSet<string>? restrictTo=null)
    {
        var index=new Dictionary<string,List<IndexedImage>>(StringComparer.Ordinal);
        using var cmd=Command(c,t,"""
            SELECT applicant_id,revision,id,kind,content FROM documents
            WHERE mime IN ('image/jpeg','image/png')
            ORDER BY CASE WHEN applicant_id=$held THEN 0 ELSE 1 END, id DESC
            """,("$held",held??""));
        using var reader=cmd.ExecuteReader();
        while(reader.Read())
        {
            string code=reader.GetString(0);
            if(held is not null && code!=held && !index.ContainsKey(held))break;
            if(restrictTo is not null && !restrictTo.Contains(code))continue;
            var applicant=ws.Find(code);
            if(applicant?.Registration is null || applicant.Status==FileStatus.Archived ||
               applicant.Revision!=reader.GetInt32(1))continue;
            var image=DocumentImage.Read((byte[])reader.GetValue(4));
            if(image is null)continue;
            if(!index.TryGetValue(code,out var list))index[code]=list=new();
            list.Add(new(reader.GetInt64(2),reader.GetString(3),image));
        }
        return index;
    }

    private static SharedDocument? SimilarFiles(string left,string right,Dictionary<string,List<IndexedImage>> index)
    {
        if(!index.TryGetValue(left,out var a) || !index.TryGetValue(right,out var b))return null;
        // Use a symmetric tie-break so reversing the applicant order gives the same evidence.
        SharedDocument? match=null;
        (long,long) best=default;
        foreach(var x in a)
        foreach(var y in b)
        {
            var rank=(Math.Max(x.Id,y.Id),Math.Min(x.Id,y.Id));
            if(rank.CompareTo(best)<=0 || !x.Image.SimilarTo(y.Image))continue;
            best=rank;
            match=new(x.Kind,y.Kind,x.Id,y.Id)
            {
                Visual=new(x.Image.Width,x.Image.Height,y.Image.Width,y.Image.Height)
            };
        }
        return match;
    }
}
