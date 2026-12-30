using System.Globalization;
using TuyenSinh.Core;
namespace TuyenSinh.Web.Services;

public sealed class DeskField(string key,string label,string declared,string before)
{
    public string Key {get;}=key;
    public string Label {get;}=label;
    public string Declared {get;}=string.IsNullOrWhiteSpace(declared)?"Chưa khai":declared;
    public string Before {get;}=before;
    public string Value {get;set;}=before;
    public static List<DeskField> For(Applicant a,ExtendedEvidence e,string kind)
    {
        var list=new List<DeskField>();
        if(a.Registration is not {Form2026:Exam2026 f} d)return list;
        static string N(decimal? value)=>value?.ToString("G29",CultureInfo.InvariantCulture)??"";
        void Row(string id,string title,string expected,string data)=>list.Add(new(id,title,expected,data));
        int index=Array.IndexOf(SqliteWorkspaceStore.Kinds,kind);
        switch(index)
        {
            case 0:
                Row("cover.name","Họ và tên",a.Name,e.TranscriptName);
                Row("cover.birth","Ngày sinh (năm-tháng-ngày)",d.BirthDate,e.TranscriptBirth);
                Row("cover.sex","Giới tính",f.Sex,e.TranscriptSex);
                Row("cover.place","Nơi sinh",f.Birthplace,e.TranscriptBirthplace);
                Row("cover.ethnicity","Dân tộc",f.Ethnicity,e.TranscriptEthnicity);break;
            case 1 or 2 or 3:
                var y=f.Years[index-1];var evidence=e.Years[index-1];string prefix=$"year.{index+9}.";
                Row(prefix+"school","Trường",y.School,evidence.School);
                if(y.Period!=SchoolYear.FullYear || evidence.Period!=SchoolYear.FullYear)break;
                Row(prefix+"academic","Học tập",y.Academic,evidence.Academic);
                Row(prefix+"conduct","Rèn luyện",y.Conduct,evidence.Conduct);
                for(int i=0;i<10;i++)Row(prefix+ReviewFields.SubjectKey(i),Exam2026.Subjects[i]+" cả năm",N(y.Marks[i]),N(evidence.Marks[i]));
                break;
            case 4 or 6:
                bool family=index==4;
                string key=family?"family.":"merit.";
                Row(key+"martyr","Người được ghi công",d.Priority,family?e.FamilyMartyr:e.MeritMartyr);
                Row(key+"reference","Số bằng","Kiểm tra hai giấy tờ",family?e.FamilyReference:e.MeritReference);break;
            case 7:
                Row("ielts.name","Tên trên IELTS",a.Name,e.IeltsName);
                Row("ielts.birth","Ngày sinh (năm-tháng-ngày)",d.BirthDate,e.IeltsBirth);
                Row("ielts.identity","Candidate ID",f.Identity,e.IeltsIdentity);
                Row("ielts.overall","Overall Band",N(f.IeltsBand),N(e.IeltsBand));
                Row("ielts.trf","Số TRF","Theo bản gốc",e.IeltsTrf);break;
        }
        return list;
    }
    public static int Commit(Applicant person,ExtendedEvidence evidence,string kind,List<DeskField> input)
    {
        var actual=For(person,evidence,kind);
        if(!actual.Select(x=>(x.Key,x.Before)).SequenceEqual(input.Select(x=>(x.Key,x.Before))))
            throw new InvalidOperationException("Nháp đã thay đổi.");
        var changes=new List<DetectedField>();
        var test=evidence.Copy();
        foreach(var row in input)
        {
            string value=row.Value.Trim();
            if(row.Before==value)continue;
            if(value.Length is 0 or >180 || value.Any(char.IsControl))throw new ArgumentException("Kiểm tra "+row.Label+". Muốn xóa, hãy dùng biểu mẫu chi tiết.");
            if(row.Key.EndsWith(".birth",StringComparison.Ordinal) && !DateOnly.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))
                throw new ArgumentException("Ngày sinh cần đúng dạng yyyy-MM-dd.");
            if(row.Key=="ielts.overall" || row.Key.StartsWith("year.") && row.Label.EndsWith(" cả năm"))value=value.Replace(',','.');
            var change=new DetectedField(row.Key,value,0,0,null);
            if(!AutomaticReview.Apply(test,change))throw new ArgumentException("Kiểm tra "+row.Label+". Điểm năm từ 0 đến 10, IELTS từ 0 đến 9 theo bước 0,5.");
            changes.Add(change);
        }
        foreach(var edit in changes)AutomaticReview.Apply(evidence,edit);
        return changes.Count;
    }
}
