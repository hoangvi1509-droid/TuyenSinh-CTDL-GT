using System.Globalization;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>One actionable item in the candidate wizard. No sensitive field values are copied into messages.</summary>
public sealed record FormChecklistItem(int Step,string Field,string Message,bool BlocksReview=true);

/// <summary>Read-only guidance from the existing demo rules, in wizard order.
/// The authoritative RegistrationRules and AdmissionWorkspace validation still run before submission.
/// Does not decide eligibility or consult other candidates' records.</summary>
public static class CandidateFormChecklist
{
    // Prefer the step being filled in. A reminder alone must never interrupt OTP.
    public static FormChecklistItem? NextRequired(IReadOnlyList<FormChecklistItem> items,int step)
    {
        FormChecklistItem? first=null;
        foreach(var item in items)
        {
            if(!item.BlocksReview)continue;
            if(item.Step==step)return item;
            first??=item;
        }
        return first;
    }

    public static List<FormChecklistItem> Inspect(CandidateDraft draft,string phone)
    {
        var items=new List<FormChecklistItem>();
        void Add(int step,string field,string message,bool blocks=true)=>items.Add(new(step,field,message,blocks));
        void Required(int step,string field,string? value){if(string.IsNullOrWhiteSpace(value))Add(step,field,"Chưa nhập thông tin.");}
        if(string.IsNullOrWhiteSpace(draft.Name)||draft.Name.Trim().Length>100)
            Add(1,"Họ tên","Nhập họ tên từ 1 đến 100 ký tự.");
        if(!DateOnly.TryParseExact(draft.Birth,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var birth)||
           birth<new DateOnly(1900,1,1)||birth>DateOnly.FromDateTime(DateTime.Today))
            Add(1,"Ngày sinh (năm-tháng-ngày)","Nhập ngày hợp lệ theo dạng năm-tháng-ngày, ví dụ 2008-01-01.");
        if(!RegistrationRules.Priorities.Contains(draft.Priority))Add(1,"Diện ưu tiên","Chọn diện ưu tiên mẫu trong danh sách.");
        if(!RegistrationRules.IsDemoPhone(phone))Add(1,"Số điện thoại","Phiên không có điện thoại mẫu hợp lệ; mở lại bằng mã tra cứu.");

        var f=draft.Exam;
        if(f is null){Add(2,"Phiếu chi tiết","Không đọc được phiếu. Nạp lại trang.");return items;}
        Required(2,"Mã ban sơ tuyển",f.BoardCode);
        Required(2,"Giới tính",f.Sex);
        if(string.IsNullOrWhiteSpace(f.Identity)||!f.Identity.StartsWith("CC-MAU-",StringComparison.Ordinal)||
           f.Identity.Length is <8 or >64||f.Identity!=f.Identity.Trim())
            Add(2,"Số căn cước (mã giả)","Dùng mã mẫu có tiền tố CC-MAU-, từ 8 đến 64 ký tự, không có khoảng trắng đầu/cuối.");
        Required(2,"Nơi đăng ký thường trú",f.Residence);
        if(f.Height is <=0 or >300)Add(2,"Chiều cao (cm)","Nếu khai, chiều cao phải lớn hơn 0 và không quá 300 cm.");
        if(f.Weight is <=0 or >500)Add(2,"Cân nặng (kg)","Nếu khai, cân nặng phải lớn hơn 0 và không quá 500 kg.");

        if(f.Years is null||f.Years.Length!=3)Add(3,"Quá trình học THPT","Cần đủ ba năm học; nạp lại hoặc liên hệ cán bộ.");
        else
        {
            for(int i=0;i<3;i++)
            {
                int grade=i+10;
                var y=f.Years[i];
                if(y is null){Add(3,$"Lớp {grade}","Thiếu dữ liệu năm học; nạp lại phiếu.");continue;}
                Required(3,$"Trường lớp {grade}",y.School);
                if(i==2 && !string.IsNullOrWhiteSpace(y.School)&&y.School.Trim().Length>100)
                    Add(3,"Trường lớp 12","Tên trường mẫu không quá 100 ký tự.");
                bool full=y.Period==SchoolYear.FullYear;
                bool incomplete=i==2&&(y.Period==SchoolYear.FirstSemester||y.Period==SchoolYear.Missing);
                if(!full&&!incomplete)Add(3,i==2?"Điểm lớp 12 đã có":$"Lớp {grade}","Chỉ lớp 12 được khai chưa đủ cả năm; kiểm tra lại dữ liệu.");
                if(full)
                {
                    Required(3,$"Học tập lớp {grade}",y.Academic);
                    Required(3,$"Rèn luyện lớp {grade}",y.Conduct);
                }
                if(incomplete)
                {
                    if(!string.IsNullOrWhiteSpace(y.Academic))Add(3,"Học tập lớp 12","Chọn chưa đủ cả năm thì phải xóa xếp loại cả năm.");
                    if(!string.IsNullOrWhiteSpace(y.Conduct))Add(3,"Rèn luyện lớp 12","Chọn chưa đủ cả năm thì phải xóa xếp loại cả năm.");
                }
                if(y.Marks is null||y.Marks.Length!=Exam2026.Subjects.Length)
                    Add(3,$"Bảng điểm lớp {grade}","Bảng điểm phải có đủ 10 cột môn; nạp lại phiếu hoặc liên hệ cán bộ.");
                else
                {
                    for(int j=0;j<y.Marks.Length;j++)
                    {
                        var mark=y.Marks[j];
                        string field=$"{Exam2026.Subjects[j]} lớp {grade}";
                        if(mark is <0 or >10)Add(3,field,"Điểm phải từ 0 đến 10 hoặc bỏ trống.");
                        else if(incomplete&&mark.HasValue)Add(3,field,"Chưa đủ cả năm: xóa điểm cả năm, không thay bằng điểm HK I.");
                    }
                    // Every year counts: the admission score is the three-year average of the chosen combination.
                    if(full && AdmissionScoring.Find(f.Combination) is { } combination)
                        foreach(int subject in combination.Subjects)
                            if(y.Marks[subject] is null)
                                Add(3,$"{Exam2026.Subjects[subject]} lớp {grade}",$"Thiếu điểm môn thuộc tổ hợp {combination.Code}; vẫn có thể nộp, chưa xếp hạng.",false);
                }
                foreach(var (marks,label) in new[]{(y.Term1Marks,"HK I"),(y.Term2Marks,"HK II"),(y.ReassessmentMarks,"đánh giá lại")})
                {
                    if(marks is null||marks.Length!=Exam2026.Subjects.Length||marks.Any(x=>x is <0 or >10))
                        Add(3,$"Dữ liệu {label} lớp {grade}","Sai cấu trúc hoặc điểm ngoài 0–10. Liên hệ cán bộ để rà soát.");
                }
                if(incomplete)Add(3,"Điểm lớp 12 đã có","Được nộp phiếu chưa đủ cả năm; cần bổ sung kết quả khi có, không thay điểm cả năm bằng HK I.",false);
            }
        }

        if(!AdmissionScoring.IsRegion(f.PriorityRegion))Add(3,"Khu vực ưu tiên","Chọn khu vực ưu tiên trong danh sách.");
        Required(4,"Địa chỉ liên hệ",f.ContactAddress);
        Required(4,"Ngành dự tuyển",f.Major);
        if(AdmissionScoring.Find(f.Combination) is null)Add(4,"Tổ hợp xét tuyển","Chọn một tổ hợp trong danh sách.");
        if(f.LanguageCertificate=="IELTS"&&(f.IeltsBand is null or <0 or >9||f.IeltsBand.Value*2!=decimal.Truncate(f.IeltsBand.Value*2)))
            Add(4,"IELTS Overall","Khai band từ 0 đến 9, theo bước 0,5.");
        if(f.LanguageCertificate=="Khác"&&string.IsNullOrWhiteSpace(f.OtherCertificate))
            Add(4,"Tên chứng chỉ","Nên ghi rõ tên chứng chỉ để cán bộ đối chiếu.",false);
        if(!f.Declaration)Add(4,"Xác nhận thông tin khai báo mô phỏng","Tích xác nhận lời cam đoan mẫu.");
        return items;
    }
}
