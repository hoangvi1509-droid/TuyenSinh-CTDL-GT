namespace TuyenSinh.Core;

public sealed record MarkDifference(AnnualCell Cell,decimal Declared);

/// <summary>Only score coordinates read on this physical page, compared within the same period.</summary>
public sealed record GradeMap(int Width,int Height,int Compared,List<MarkDifference> Differences)
{
    public static GradeMap? Compare(string tsv,SchoolYear year)
    {
        if(tsv.Length>2_000_000)return null;
        int width=0,height=0;
        foreach(var line in tsv.Split('\n'))
        {
            var p=line.Split('\t');
            if(p.Length!=12 || p[0]!="1")continue;
            if(width!=0 || p[1]!="1" || p[6]!="0" || p[7]!="0" ||
                !int.TryParse(p[8],out width) || !int.TryParse(p[9],out height) ||
                width is <=0 or >20000 || height is <=0 or >20000)return null;
        }
        if(width==0)return null;
        var gaps=new List<MarkDifference>();int compared=0;
        foreach(var cell in GradeTableOcr.TranscriptCells(tsv))
        {
            if(!cell.Available(year) || cell.Current(year) is not decimal declared)continue;
            if(cell.X+cell.Width>width || cell.Y+cell.Height>height)return null;
            compared++;
            if(cell.Mark!=declared)gaps.Add(new(cell,declared));
        }
        return new(width,height,compared,gaps);
    }
}
