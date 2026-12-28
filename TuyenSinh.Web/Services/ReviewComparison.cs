using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public enum IssueChange { Resolved, StillOpen, NewIssue, NotRechecked }
public sealed record IssueComparison(string Field,CheckItem? Before,CheckItem? Now,IssueChange Change);

/// <summary>Read-only comparison of two short checklists from the same application.
/// A missing row is not proof that a discrepancy has been fixed.</summary>
public static class ReviewComparison
{
    public static List<IssueComparison> Compare(ReviewRound previous,string id,CheckItem[] current)
    {
        if(previous.ApplicantId!=id)throw new ArgumentException("Chỉ so sánh các lần kiểm tra của cùng một hồ sơ.");
        var output=new List<IssueComparison>();
        var used=new bool[current.Length];
        // Unknown historic fields keep their original identity instead of sharing a null key.
        static string Key(CheckItem x)=>x.FieldId is string id?"id:"+id:"legacy:"+x.Field;
        var keys=Array.ConvertAll(current,Key);
        foreach(var old in previous.Items)
        {
            string oldKey=Key(old);
            int index=-1;
            for(int i=0;i<current.Length;i++)
                if(!used[i] && oldKey==keys[i]){index=i;break;}
            if(index<0)
            {
                if(!old.Matches)output.Add(new(old.Caption,old,null,IssueChange.NotRechecked));
                continue;
            }
            used[index]=true;
            var next=current[index];
            if(old.Matches && next.Matches)continue;
            var kind=next.Matches?IssueChange.Resolved:old.Matches?IssueChange.NewIssue:IssueChange.StillOpen;
            output.Add(new(next.Caption,old,next,kind));
        }
        for(int i=0;i<current.Length;i++)
            if(!used[i] && !current[i].Matches)
                output.Add(new(current[i].Caption,null,current[i],IssueChange.NewIssue));
        return output;
    }

    public static string AppendRequest(string note,CheckItem item,string action)
    {
        if(item.Matches || action is not ("Kiểm tra phiếu" or "Bổ sung tệp" or "Xác minh thêm"))
            throw new ArgumentException("Hãy chọn một mục cần xử lý và một yêu cầu.");
        string line=action+" – "+item.Caption+".";
        if(note.Split('\n').Any(x=>x.Trim()==line))return note;
        string proposed=string.IsNullOrWhiteSpace(note)?line:note.TrimEnd()+"\n"+line;
        if(proposed.Length>500)throw new ArgumentException("Ghi chú sẽ vượt 500 ký tự. Hãy rút gọn trước khi chèn.");
        return proposed;
    }
}
