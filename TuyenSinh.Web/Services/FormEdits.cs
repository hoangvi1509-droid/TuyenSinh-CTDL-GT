using System.Globalization;
using TuyenSinh.Core;
namespace TuyenSinh.Web.Services;

public sealed record FieldEdit(string Field,string Before,string After);
public sealed record FormEdits(int Revision,DateTimeOffset Time,string Source,FieldEdit[] Items)
{
    public static FieldEdit[] Compare(Applicant old,Applicant current)
    {
        var rows=new List<FieldEdit>();
        void Add(string name,object? a,object? b)
        {
            if(Equals(a,b))return;
            static string Format(object? value)=>value switch
            {
                bool flag=>flag?"Có":"Không",null or ""=>"—",
                _=>Convert.ToString(value,CultureInfo.InvariantCulture)??"—"
            };
            rows.Add(new(name,Format(a),Format(b)));
        }
        Add("Họ tên",old.Name,current.Name);Add("Nhóm",old.Group,current.Group);
        var r=old.Registration;var s=current.Registration;
        Add("Ngày sinh",r?.BirthDate,s?.BirthDate);Add("Ưu tiên",r?.Priority,s?.Priority);
        Add("Số điện thoại mẫu",r?.Phone,s?.Phone);
        var a=r?.Form2026;var b=s?.Form2026;
        if(a is null || b is null)
        {
            Add("Trường",r?.School,s?.School);Add("Điểm 1",old.Score1,current.Score1);
            Add("Điểm 2",old.Score2,current.Score2);Add("Điểm 3",old.Score3,current.Score3);
            Add("Phiếu 2026",a is not null,b is not null);return rows.ToArray();
        }
        Add("Ban sơ tuyển",a.BoardCode,b.BoardCode);Add("Đối tượng",a.CandidateType,b.CandidateType);
        Add("Giới tính",a.Sex,b.Sex);Add("Chiều cao",a.Height,b.Height);Add("Cân nặng",a.Weight,b.Weight);
        Add("Nơi sinh",a.Birthplace,b.Birthplace);Add("Dân tộc",a.Ethnicity,b.Ethnicity);
        Add("Căn cước mẫu",a.Identity,b.Identity);Add("Thường trú",a.Residence,b.Residence);
        Add("Mã tỉnh",a.ProvinceCode,b.ProvinceCode);Add("Mã xã",a.CommuneCode,b.CommuneCode);
        Add("Năm nhập ngũ",a.ServiceYear,b.ServiceYear);Add("Nơi đóng quân",a.ServiceLocation,b.ServiceLocation);
        Add("Tỉnh đóng quân",a.ServiceProvince,b.ServiceProvince);Add("Xã đóng quân",a.ServiceCommune,b.ServiceCommune);
        Add("T11 · nơi học",a.T11Location,b.T11Location);Add("T11 · ban",a.T11Board,b.T11Board);
        for(int i=0;i<3;i++)
        {
            var x=a.Years[i];var y=b.Years[i];string p=$"Lớp {10+i} · ";
            Add(p+"Kỳ",x.Period,y.Period);Add(p+"Trường",x.School,y.School);
            Add(p+"Mã tỉnh",x.ProvinceCode,y.ProvinceCode);Add(p+"Mã trường",x.SchoolCode,y.SchoolCode);
            Add(p+"Khu vực",x.Region,y.Region);Add(p+"Học tập",x.Academic,y.Academic);
            Add(p+"Rèn luyện",x.Conduct,y.Conduct);Add(p+"Học tập HK I",x.Term1Academic,y.Term1Academic);
            Add(p+"Rèn luyện HK I",x.Term1Conduct,y.Term1Conduct);
            for(int j=0;j<Exam2026.Subjects.Length;j++)
            {
                string subject=p+Exam2026.Subjects[j]+" · ";
                Add(subject+"HK I",x.Term1Marks[j],y.Term1Marks[j]);
                Add(subject+"HK II",x.Term2Marks[j],y.Term2Marks[j]);
                Add(subject+"Cả năm",x.Marks[j],y.Marks[j]);
                Add(subject+"Thi lại",x.ReassessmentMarks[j],y.ReassessmentMarks[j]);
            }
        }
        Add("Năm tốt nghiệp",a.GraduationYear,b.GraduationYear);Add("Số báo danh",a.ExamNumber,b.ExamNumber);
        Add("Khu vực ưu tiên",a.PriorityRegion,b.PriorityRegion);Add("Ngoại ngữ",a.ForeignLanguage,b.ForeignLanguage);
        Add("Giải thưởng",a.Awards,b.Awards);Add("Chứng chỉ",a.LanguageCertificate,b.LanguageCertificate);
        Add("IELTS",a.IeltsBand,b.IeltsBand);Add("Chứng chỉ khác",a.OtherCertificate,b.OtherCertificate);
        Add("Liên hệ",a.ContactAddress,b.ContactAddress);Add("Phương thức",a.Method,b.Method);
        Add("Trường dự tuyển",a.Academy,b.Academy);Add("Mã trường dự tuyển",a.AcademyCode,b.AcademyCode);
        Add("Ngành",a.Major,b.Major);Add("Mã ngành",a.MajorCode,b.MajorCode);
        Add("Bài thi",a.ExamCode,b.ExamCode);Add("Tổ hợp",a.Combination,b.Combination);
        Add("Cam đoan",a.Declaration,b.Declaration);
        return rows.ToArray();
    }
}
