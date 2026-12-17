using TuyenSinh.Core;
namespace TuyenSinh.Web.Services;
public sealed record ChecklistItem(string Kind, bool HasCurrent, bool HasOlder, string Note);
/// <summary>Display-only suggestions. No decision on document authenticity or eligibility.</summary>
public static class PortalChecklist
{
    public static List<ChecklistItem> Build(Applicant applicant, IReadOnlyList<StoredDocument> documents)
    {
        var result=new List<ChecklistItem>();
        void Add(string kind, string note)
        {
            bool current=false,older=false;
            foreach(var doc in documents)
            {
                if(doc.ApplicantId!=applicant.Id || doc.Kind!=kind)continue;
                if(doc.Revision==applicant.Revision)current=true;
                else if(doc.Revision<applicant.Revision)older=true;
            }
            result.Add(new(kind,current,older,note));
        }
        var f=applicant.Registration?.Form2026;
        Add("Bìa học bạ","Thông tin cá nhân");
        Add("Học bạ lớp 10","Bảng điểm cả năm");
        Add("Học bạ lớp 11","Bảng điểm cả năm");
        Add("Học bạ lớp 12",f?.Years[2].Period==SchoolYear.FirstSemester?"Có thể nộp HK I; bổ sung cả năm khi có.":"Kiểm tra đủ kết quả cả năm; tệp đã lưu không đồng nghĩa đủ điểm.");
        if(applicant.Registration?.Priority==RegistrationRules.FamilyPriority)
        {
            Add("Chứng nhận gia đình liệt sĩ","Đối chiếu người được ghi công");
            Add("Danh sách thân nhân","Đối chiếu quan hệ");
            Add("Bằng Tổ quốc ghi công","Đối chiếu số bằng và người được ghi công");
        }
        else if(applicant.Registration is RegistrationDetails d && d.Priority!=RegistrationRules.NoPriority)
            Add("Chứng từ khác","Diện ưu tiên mẫu khác; cần cán bộ rà soát quy tắc.");
        if(f?.LanguageCertificate=="IELTS")Add("IELTS","Đối chiếu thông tin chứng chỉ");
        else if(f?.LanguageCertificate=="Khác")
        {
            bool found=false;foreach(var item in result)if(item.Kind=="Chứng từ khác")found=true;
            if(!found)Add("Chứng từ khác","Chứng chỉ ngoại ngữ khác; cần cán bộ rà soát.");
        }
        return result;
    }
    public static int CurrentCount(IReadOnlyList<ChecklistItem> items){int n=0;foreach(var item in items)if(item.HasCurrent)n++;return n;}
}
