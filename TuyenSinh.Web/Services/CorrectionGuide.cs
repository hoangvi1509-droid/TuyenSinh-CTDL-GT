using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Only navigation hints for a previous review. A discrepancy never decides which value is correct.</summary>
public sealed record CorrectionTarget(int Step=0,string Field="",string DocumentKind="");

public static class CorrectionGuide
{
    public static CorrectionTarget For(string check)
    {
        const string cover="Bìa học bạ";
        const string family="Chứng nhận gia đình liệt sĩ";
        const string merit="Bằng Tổ quốc ghi công";
        const string ielts="IELTS";
        for(int grade=10;grade<=12;grade++)
        {
            string prefix=$"Lớp {grade} / ";
            if(!check.StartsWith(prefix,StringComparison.Ordinal))continue;
            string label=check[prefix.Length..];
            string doc=$"Học bạ lớp {grade}";
            if(label=="Kỳ dữ liệu" && grade==12)return new(3,"Tình trạng dữ liệu lớp 12",doc);
            if(label is "Trường" or "Học tập" or "Rèn luyện" || Exam2026.Subjects.Contains(label))
                return new(3,$"{label} lớp {grade}",doc);
            return new(DocumentKind:doc);
        }
        return check switch
        {
            "Học bạ / Họ tên"=>new(1,"Họ tên mẫu",cover),
            "Học bạ / Ngày sinh"=>new(1,"Ngày sinh (yyyy-MM-dd)",cover),
            "Học bạ / Giới tính"=>new(2,"Giới tính",cover),
            "Học bạ / Nơi sinh"=>new(2,"Nơi sinh",cover),
            "Học bạ / Dân tộc"=>new(2,"Dân tộc (mẫu)",cover),
            "Giấy chứng nhận gia đình liệt sĩ"=>new(1,"Ưu tiên khai báo",family),
            "Danh sách thân nhân"=>new(DocumentKind:"Danh sách thân nhân"),
            "Bằng Tổ quốc ghi công"=>new(DocumentKind:merit),
            "IELTS / Họ tên (Latin)"=>new(1,"Họ tên mẫu",ielts),
            "IELTS / Ngày sinh"=>new(1,"Ngày sinh (yyyy-MM-dd)",ielts),
            "IELTS / Candidate ID"=>new(2,"Mã căn cước giả lập (CC-MAU-...)",ielts),
            "IELTS / Overall"=>new(4,"IELTS Overall",ielts),
            "IELTS / Phiếu kết quả"=>new(4,"Chứng chỉ ngoại ngữ",ielts),
            "IELTS / TRF"=>new(DocumentKind:ielts),
            "Chứng chỉ khác"=>new(4,"Chứng chỉ ngoại ngữ","Chứng từ khác"),
            "Diện ưu tiên khác"=>new(1,"Ưu tiên khai báo","Chứng từ khác"),
            _=>new()
        };
    }
}
