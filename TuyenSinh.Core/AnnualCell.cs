namespace TuyenSinh.Core;

public sealed record AnnualCell(int Subject,decimal Mark,int X,int Y,int Width,int Height,decimal Confidence,int Column=2)
{
    public string Label=>Column switch{0=>"HK I",1=>"HK II",2=>"Cả năm",_=>throw new InvalidOperationException()};
    public bool Available(SchoolYear year)=>year.Period==SchoolYear.FullYear ||
        (year.Period==SchoolYear.FirstSemester && Column==0);
    public decimal? Current(SchoolYear year)=>MarkChange.Values(year,Column)[Subject];
}

/// <summary>A pending change to a particular row. A stale batch cannot overwrite manual edits.</summary>
public sealed record MarkChange(int Subject,decimal? Before,decimal After,int Column=2)
{
    internal static decimal?[] Values(SchoolYear row,int column)=>column switch
    {
        0=>row.Term1Marks,1=>row.Term2Marks,2=>row.Marks,
        _=>throw new InvalidOperationException("Kỳ điểm không hợp lệ.")
    };

    public static void Apply(SchoolYear row,IReadOnlyList<MarkChange> changes,bool undo=false)
    {
        if(row.Period is not (SchoolYear.FullYear or SchoolYear.FirstSemester) || changes.Count==0 || changes.Count>3*Exam2026.Subjects.Length)
            throw new InvalidOperationException("Kiểm tra kỳ dữ liệu và các ô đã chọn.");
        var seen=new bool[Exam2026.Subjects.Length,3];
        foreach(var change in changes)
        {
            int i=change.Subject;
            int c=change.Column;
            if(i<0 || i>=Exam2026.Subjects.Length || c is <0 or >2 || seen[i,c] ||
               (row.Period==SchoolYear.FirstSemester && c!=0) || change.Before is <0 or >10 || change.After is <0 or >10 || change.After!=decimal.Round(change.After,1))
                throw new InvalidOperationException("Ô điểm không hợp lệ hoặc bị trùng.");
            if(Values(row,c)[i]!=(undo?change.After:change.Before))
                throw new InvalidOperationException("Ô điểm đã thay đổi. Giữ nguyên dữ liệu hiện tại và đọc lại ảnh nếu cần.");
            seen[i,c]=true;
        }
        foreach(var change in changes)Values(row,change.Column)[change.Subject]=undo?change.Before:change.After;
    }
}
