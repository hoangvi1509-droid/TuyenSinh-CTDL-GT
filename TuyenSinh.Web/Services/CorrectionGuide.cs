using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record CorrectionTarget(int Step=0,string Field="",string DocumentKind="");

/// <summary>Route by stable IDs. A paper mismatch never decides which value is correct.</summary>
public static class CorrectionGuide
{
    public static CorrectionTarget For(string check)
    {
        if(ReviewFields.Resolve(check) is ReviewField field)return ForId(field.Id);
        // Offer the upload category only for unrecognised historical columns of a known year.
        for(int grade=10;grade<=12;grade++)
            if(check.StartsWith($"Lớp {grade} / ",StringComparison.Ordinal))return new(DocumentKind:$"Học bạ lớp {grade}");
        return new();
    }

    public static CorrectionTarget ForId(string? id)
    {
        if(id is null)return new();
        const string cover="Bìa học bạ",family="Chứng nhận gia đình liệt sĩ",ielts="IELTS";
        for(int grade=10;grade<=12;grade++)
        {
            string prefix=$"year.{grade}.";
            if(!id.StartsWith(prefix,StringComparison.Ordinal))continue;
            string key=id[prefix.Length..],doc=$"Học bạ lớp {grade}";
            if(key=="period" && grade==12)return new(3,"Tình trạng dữ liệu lớp 12",doc);
            string? label=key switch {"school"=>"Trường","academic"=>"Học tập","conduct"=>"Rèn luyện",_=>null};
            for(int j=0;j<Exam2026.Subjects.Length;j++)
                if(key==ReviewFields.SubjectKey(j))label=Exam2026.Subjects[j];
            if(label is not null)return new(3,$"{label} lớp {grade}",doc);
            return key is "period" or "marks"?new(DocumentKind:doc):new();
        }
        return id switch
        {
            "cover.name"=>new(1,"Họ tên mẫu",cover),
            "cover.birth"=>new(1,"Ngày sinh (yyyy-MM-dd)",cover),
            "cover.sex"=>new(2,"Giới tính",cover),
            "cover.place"=>new(2,"Nơi sinh",cover),
            "cover.ethnicity"=>new(2,"Dân tộc (mẫu)",cover),
            "cover.id"=>new(DocumentKind:cover),
            "family.certificate"=>new(1,"Ưu tiên khai báo",family),
            "family.relatives"=>new(DocumentKind:"Danh sách thân nhân"),
            "family.merit"=>new(DocumentKind:"Bằng Tổ quốc ghi công"),
            "ielts.name"=>new(1,"Họ tên mẫu",ielts),
            "ielts.birth"=>new(1,"Ngày sinh (yyyy-MM-dd)",ielts),
            "ielts.identity"=>new(2,"Mã căn cước giả lập (CC-MAU-...)",ielts),
            "ielts.overall"=>new(4,"IELTS Overall",ielts),
            "ielts.report"=>new(4,"Chứng chỉ ngoại ngữ",ielts),
            "ielts.trf"=>new(DocumentKind:ielts),
            "language.other"=>new(4,"Chứng chỉ ngoại ngữ","Chứng từ khác"),
            "priority.other"=>new(1,"Ưu tiên khai báo","Chứng từ khác"),
            _=>new()
        };
    }

    public static string[] Documents(CheckItem row)
    {
        string? id=row.FieldId;
        if(id=="record.required")return ["Bìa học bạ","Học bạ lớp 10","Học bạ lớp 11","Học bạ lớp 12"];
        if(id is "record.school" or "record.score1" or "record.score2" or "record.score3")return ["Học bạ lớp 12"];
        if(id is "family.name" or "family.reference")return ["Chứng nhận gia đình liệt sĩ","Bằng Tổ quốc ghi công"];
        if(id is "family.confirm")return ["Danh sách thân nhân","Chứng nhận gia đình liệt sĩ","Bằng Tổ quốc ghi công"];
        if(id?.StartsWith("priority.",StringComparison.Ordinal)==true)return ["Chứng từ khác"];
        string kind=ForId(id).DocumentKind;
        return kind.Length==0?[]:[kind];
    }
}
