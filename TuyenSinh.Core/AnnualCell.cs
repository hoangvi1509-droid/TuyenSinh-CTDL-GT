namespace TuyenSinh.Core;

public sealed record AnnualCell(int Subject,decimal Mark,int X,int Y,int Width,int Height,decimal Confidence);

/// <summary>A pending change to a particular row. A stale batch cannot overwrite manual edits.</summary>
public sealed record MarkChange(int Subject,decimal? Before,decimal After)
{
    public static void Apply(SchoolYear row,IReadOnlyList<MarkChange> changes,bool undo=false)
    {
        if(row.Period!=SchoolYear.FullYear || changes.Count==0 || changes.Count>Exam2026.Subjects.Length)
            throw new InvalidOperationException("Chỉ áp dụng cho lớp có dữ liệu cả năm và ít nhất một ô đã chọn.");
        var seen=new bool[Exam2026.Subjects.Length];
        foreach(var change in changes)
        {
            int i=change.Subject;
            if(i<0 || i>=seen.Length || seen[i] || change.After is <0 or >10 || change.After!=decimal.Round(change.After,1))
                throw new InvalidOperationException("Ô điểm không hợp lệ hoặc bị trùng.");
            if(row.Marks[i]!=(undo?change.After:change.Before))
                throw new InvalidOperationException("Ô điểm đã thay đổi. Giữ nguyên dữ liệu hiện tại và đọc lại ảnh nếu cần.");
            seen[i]=true;
        }
        foreach(var change in changes)row.Marks[change.Subject]=undo?change.Before:change.After;
    }
}
