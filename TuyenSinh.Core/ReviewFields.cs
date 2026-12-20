namespace TuyenSinh.Core;

/// <summary>Id is used by application logic. StorageName is the immutable V5.5 wire value
/// used by both the SQL field column and existing snapshots. Only Caption is user-facing.</summary>
public sealed record ReviewField(string Id,string StorageName,string Caption);

public static class ReviewFields
{
    private static readonly string[] SubjectKeys =
        ["math","physics","chemistry","biology","literature","history","geography","language","informatics","technology"];
    private static readonly ReviewField[] Entries=Build();
    public static IReadOnlyList<ReviewField> All {get;}=Array.AsReadOnly(Entries);
    public static string SubjectKey(int index)=>SubjectKeys[index];

    private static ReviewField[] Build()
    {
        var result=new List<ReviewField>();
        void Add(string id,string stored,string? caption=null)=>result.Add(new(id,stored,caption??stored));
        Add("record.required","Học bạ");
        Add("cover.id","Học bạ / Mã hồ sơ mẫu");
        Add("cover.name","Học bạ / Họ tên");
        Add("cover.birth","Học bạ / Ngày sinh");
        Add("cover.sex","Học bạ / Giới tính");
        Add("cover.place","Học bạ / Nơi sinh","Nơi sinh trên học bạ");
        Add("cover.ethnicity","Học bạ / Dân tộc");
        Add("record.school","Học bạ / Trường");
        for(int i=1;i<=3;i++)Add("record.score"+i,"Học bạ / Điểm "+i);
        string[] oldSubjects=["Toán","Vật lí","Hóa học","Sinh học","Ngữ văn","Lịch sử","Địa lí","Ngoại ngữ","Tin học","Công nghệ"];
        for(int grade=10;grade<=12;grade++)
        {
            string key=$"year.{grade}.",old=$"Lớp {grade} / ";
            Add(key+"school",old+"Trường");
            Add(key+"period",old+"Kỳ dữ liệu");
            Add(key+"academic",old+"Học tập");
            Add(key+"conduct",old+"Rèn luyện");
            Add(key+"marks",old+"Bảng điểm");
            for(int j=0;j<SubjectKeys.Length;j++)
                Add(key+SubjectKeys[j],old+oldSubjects[j],old+Exam2026.Subjects[j]);
        }
        Add("family.certificate","Giấy chứng nhận gia đình liệt sĩ");
        Add("family.merit","Bằng Tổ quốc ghi công");
        Add("family.name","Người được ghi công");
        Add("family.reference","Số bằng nếu có trên giấy gia đình");
        Add("family.relatives","Danh sách thân nhân");
        Add("family.confirm","Cán bộ rà soát quan hệ, định danh và chứng từ");
        Add("priority.other","Diện ưu tiên khác");
        Add("priority.required","Chứng nhận ưu tiên");
        Add("priority.id","Chứng nhận / Mã hồ sơ mẫu");
        Add("priority.name","Chứng nhận / Họ tên");
        Add("priority.birth","Chứng nhận / Ngày sinh");
        Add("priority.category","Chứng nhận / Diện ưu tiên");
        Add("priority.number","Chứng nhận / Số giấy mẫu");
        Add("ielts.report","IELTS / Phiếu kết quả");
        Add("ielts.name","IELTS / Họ tên (Latin)");
        Add("ielts.birth","IELTS / Ngày sinh");
        Add("ielts.identity","IELTS / Candidate ID");
        Add("ielts.overall","IELTS / Overall");
        Add("ielts.trf","IELTS / TRF");
        Add("language.other","Chứng chỉ khác");
        Add("legacy.documents","Giấy tờ mẫu V1.0");
        return result.ToArray();
    }

    public static string StorageName(string id)
    {
        foreach(var field in Entries)if(field.Id==id)return field.StorageName;
        throw new ArgumentException("Mã trường đối chiếu chưa được khai báo.",nameof(id));
    }

    public static ReviewField? Resolve(string value)
    {
        foreach(var field in Entries)
            if(value==field.StorageName || value==field.Id || value==field.Caption)return field;
        return null;
    }
}
