using TuyenSinh.Core;
namespace TuyenSinh.Web.Services;
public sealed record ChecklistItem(string Kind, bool HasCurrent, bool HasOlder, string Note);
public sealed record DocumentSuggestion(string Kind,string Note);
/// <summary>Display-only suggestions. No decision on document authenticity or eligibility.</summary>
public static class PortalChecklist
{
    /// <summary>Shared guidance for the draft preview and submitted-document checklist.</summary>
    public static List<DocumentSuggestion> Suggest(string? priority,Exam2026? f)
    {
        var result=new List<DocumentSuggestion>();
        void Add(string kind,string note)
        {
            int existing=result.FindIndex(x=>x.Kind==kind);
            if(existing>=0)result[existing]=result[existing] with {Note=result[existing].Note+" "+note};
            else result.Add(new(kind,note));
        }
        Add("Bìa học bạ","Thông tin cá nhân");
        Add("Học bạ lớp 10","Bảng điểm cả năm");
        Add("Học bạ lớp 11","Bảng điểm cả năm");
        string? period=f is not null && f.Years is {Length:3} years ? years[2]?.Period : null;
        Add("Học bạ lớp 12",period==SchoolYear.FirstSemester?"Có thể nộp HK I; bổ sung cả năm khi có.":
            period==SchoolYear.Missing?"Bổ sung kết quả học tập khi có.":"Kiểm tra đủ kết quả cả năm; tệp đã lưu không đồng nghĩa đủ điểm.");
        if(priority==RegistrationRules.FamilyPriority)
        {
            Add("Chứng nhận gia đình liệt sĩ","Đối chiếu người được ghi công");
            Add("Danh sách thân nhân","Đối chiếu quan hệ");
            Add("Bằng Tổ quốc ghi công","Đối chiếu số bằng và người được ghi công");
        }
        else if(priority is not null&&priority!=RegistrationRules.NoPriority)
            Add("Chứng từ khác","Diện ưu tiên mẫu khác; cần cán bộ rà soát quy tắc.");
        if(f?.LanguageCertificate=="IELTS")Add("IELTS","Đối chiếu thông tin chứng chỉ");
        else if(f?.LanguageCertificate=="Khác")Add("Chứng từ khác","Chứng chỉ ngoại ngữ khác; cần cán bộ rà soát.");
        return result;
    }
    public static List<ChecklistItem> Build(Applicant applicant, IReadOnlyList<StoredDocument> documents)
    {
        var result=new List<ChecklistItem>();
        foreach(var suggestion in Suggest(applicant.Registration?.Priority,applicant.Registration?.Form2026))
        {
            bool current=false,older=false;
            foreach(var doc in documents)
            {
                if(doc.ApplicantId!=applicant.Id||doc.Kind!=suggestion.Kind)continue;
                if(doc.Revision==applicant.Revision)current=true;
                else if(doc.Revision<applicant.Revision)older=true;
            }
            result.Add(new(suggestion.Kind,current,older,suggestion.Note));
        }
        return result;
    }
    public static int CurrentCount(IReadOnlyList<ChecklistItem> items){int n=0;foreach(var item in items)if(item.HasCurrent)n++;return n;}
}
