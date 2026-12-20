using System.Globalization;
using System.Text;
namespace TuyenSinh.Core;

// Mô hình dựa trên bố cục phiếu mẫu do người dùng cung cấp; không phải quy chế tuyển sinh.
public sealed class SchoolYear
{
    public const string FullYear="Cả năm", FirstSemester="Học kỳ I", Missing="Chưa có";
    // Marks luôn là điểm cả năm; không lấy điểm HK I thay thế.
    public string Period {get;set;}=FullYear;
    public string Term1Academic {get;set;}="";
    public string Term1Conduct {get;set;}="";
    public decimal?[] Term1Marks {get;set;}=new decimal?[10];
    public decimal?[] Term2Marks {get;set;}=new decimal?[10];
    public decimal?[] ReassessmentMarks {get;set;}=new decimal?[10];
    public string School {get;set;}="";
    public string Region {get;set;}="";
    public string ProvinceCode {get;set;}="";
    public string SchoolCode {get;set;}="";
    public string Academic {get;set;}="";
    public string Conduct {get;set;}="";
    public decimal?[] Marks {get;set;}=new decimal?[10];
    public void ValidateShape()
    {
        foreach(var values in new[]{Marks,Term1Marks,Term2Marks,ReassessmentMarks})
        {
            if(values is null || values.Length!=Exam2026.Subjects.Length)throw new ArgumentException("Bảng điểm phải có đúng 10 cột cho mỗi kỳ.");
            foreach(var value in values)if(value is <0 or >10)throw new ArgumentException("Điểm học bạ phải từ 0 đến 10 hoặc để trống.");
        }
    }
    public SchoolYear Copy()=>new(){Period=Period,Term1Academic=Term1Academic,Term1Conduct=Term1Conduct,Term1Marks=(decimal?[])Term1Marks.Clone(),Term2Marks=(decimal?[])Term2Marks.Clone(),ReassessmentMarks=(decimal?[])ReassessmentMarks.Clone(),School=School,Region=Region,ProvinceCode=ProvinceCode,SchoolCode=SchoolCode,Academic=Academic,Conduct=Conduct,Marks=(decimal?[])Marks.Clone()};
}
public sealed class Exam2026
{
    public static readonly string[] Subjects=["Toán","Vật lí","Hóa học","Sinh học","Ngữ văn","Lịch sử","Địa lí","Ngoại ngữ","Tin học","Công nghệ"];
    public string BoardCode {get;set;}="";
    public string CandidateType {get;set;}="Đối tượng khác";
    public string Sex {get;set;}="";
    public decimal? Height {get;set;}
    public decimal? Weight {get;set;}
    public decimal? BMI
    {
        get
        {
            // The preview must not crash a Blazor circuit while an invalid number is being typed.
            if(Height is not decimal h||Weight is not decimal w||h<=0||h>300||w<=0||w>500)return null;
            try
            {
                decimal area=h*h/10000m;
                return area>0?Math.Round(w/area,1):null;
            }
            catch(OverflowException){return null;}
        }
    }
    public string Birthplace {get;set;}="";
    public string Ethnicity {get;set;}="";
    public string Identity {get;set;}="";
    public string Residence {get;set;}="";
    public string ProvinceCode {get;set;}="";
    public string CommuneCode {get;set;}="";
    public string ServiceYear {get;set;}="";
    public string ServiceLocation {get;set;}="";
    public string ServiceProvince {get;set;}="";
    public string ServiceCommune {get;set;}="";
    public string T11Location {get;set;}="";
    public string T11Board {get;set;}="";
    public SchoolYear[] Years {get;set;}=[new(),new(),new()];
    public string GraduationYear {get;set;}="2026";
    public string ExamNumber {get;set;}="";
    public string PriorityRegion {get;set;}="";
    public string ForeignLanguage {get;set;}="Tiếng Anh";
    public string Awards {get;set;}="";
    public string LanguageCertificate {get;set;}="Không khai";
    public decimal? IeltsBand {get;set;}
    public string OtherCertificate {get;set;}="";
    public string ContactAddress {get;set;}="";
    public string Method {get;set;}="3";
    public string Academy {get;set;}="Học viện Kỹ thuật và Công nghệ An ninh";
    public string AcademyCode {get;set;}="KTH";
    public string Major {get;set;}="Nhóm ngành Kỹ thuật - Hậu cần";
    public string MajorCode {get;set;}="7480200";
    public string ExamCode {get;set;}="CA2";
    public string Combination {get;set;}="A00";
    public bool Declaration {get;set;}
    public Exam2026 Copy(){var clone=(Exam2026)MemberwiseClone();clone.Years=new SchoolYear[Years.Length];for(int i=0;i<Years.Length;i++)clone.Years[i]=Years[i].Copy();return clone;}
    public static Exam2026 Sample(){var f=new Exam2026{BoardCode="MAU-24",Sex="Nữ",Height=160,Weight=50,Birthplace="Tỉnh mẫu",Ethnicity="Dữ liệu mẫu",Identity="CC-MAU-037",Residence="Địa chỉ giả lập",ProvinceCode="MAU",CommuneCode="MAU-01",ExamNumber="SBD-MAU-037",PriorityRegion="2",ContactAddress="Địa chỉ liên hệ mẫu",Declaration=true};for(int i=0;i<3;i++){f.Years[i].School="THPT mô phỏng";f.Years[i].Region="2";f.Years[i].ProvinceCode="MAU";f.Years[i].SchoolCode="THPT-MAU";f.Years[i].Academic="Tốt";f.Years[i].Conduct="Tốt";f.Years[i].Marks[0]=8+i*0.2m;f.Years[i].Marks[1]=8.5m;f.Years[i].Marks[2]=9;}return f;}
    public bool HasRankingScores => Years.Length==3 && Years[2].Period==SchoolYear.FullYear && Years[2].Marks.Length==10 && Years[2].Marks[0].HasValue && Years[2].Marks[1].HasValue && Years[2].Marks[2].HasValue;
    public void Validate(){
        if(!Declaration)throw new ArgumentException("Cần xác nhận lời cam đoan mô phỏng.");
        if(string.IsNullOrWhiteSpace(BoardCode)||string.IsNullOrWhiteSpace(Sex)||string.IsNullOrWhiteSpace(Identity)||string.IsNullOrWhiteSpace(Residence)||string.IsNullOrWhiteSpace(ContactAddress)||string.IsNullOrWhiteSpace(Major)||string.IsNullOrWhiteSpace(Combination))throw new ArgumentException("Thiếu trường bắt buộc của phiếu chi tiết.");
        if(string.IsNullOrWhiteSpace(Identity) || !Identity.StartsWith("CC-MAU-",StringComparison.Ordinal) || Identity.Length is <8 or >64 || Identity!=Identity.Trim())throw new ArgumentException("Chỉ dùng mã căn cước giả lập bắt đầu CC-MAU-; không nhập CCCD thật.");
        if(Height is <=0 or >300 || Weight is <=0 or >500)throw new ArgumentException("Chiều cao hoặc cân nặng ngoài phạm vi nhập mẫu.");
        if(Years is null || Years.Length!=3)throw new ArgumentException("Cần đủ ba năm học.");
        for(int i=0;i<Years.Length;i++){
            var y=Years[i] ?? throw new ArgumentException("Thiếu năm học.");
            y.ValidateShape();
            if(string.IsNullOrWhiteSpace(y.School)||y.Marks.Length!=Subjects.Length)throw new ArgumentException("Nhập trường và bảng điểm đúng cấu trúc cho từng lớp.");
            if(y.Period!=SchoolYear.FullYear && (i!=2 || (y.Period!=SchoolYear.FirstSemester && y.Period!=SchoolYear.Missing)))throw new ArgumentException("Chỉ lớp 12 được khai chưa đủ cả năm trong bản mẫu.");
            if(y.Period==SchoolYear.FullYear && (string.IsNullOrWhiteSpace(y.Academic)||string.IsNullOrWhiteSpace(y.Conduct)))throw new ArgumentException("Nhập kết quả học tập/rèn luyện cả năm hoặc chọn lớp 12 chưa có kết quả cả năm.");
            foreach(var m in y.Marks){if(m is <0 or >10)throw new ArgumentException("Điểm từng môn phải từ 0 đến 10 hoặc bỏ trống.");if(y.Period!=SchoolYear.FullYear && m.HasValue)throw new ArgumentException("Lớp 12 chưa có kết quả cả năm: xóa điểm cả năm, không điền điểm học kỳ vào cột này.");}
            if(y.Period!=SchoolYear.FullYear && (!string.IsNullOrWhiteSpace(y.Academic)||!string.IsNullOrWhiteSpace(y.Conduct)))throw new ArgumentException("Lớp 12 chưa có kết quả cả năm: để trống học tập/rèn luyện cả năm.");
        }
        if(LanguageCertificate=="IELTS" && (IeltsBand is null or <0 or >9 || IeltsBand.Value*2!=decimal.Truncate(IeltsBand.Value*2)))throw new ArgumentException("IELTS cần band 0–9 theo bước 0,5.");
    }
}
public sealed class RelativeEntry {public string Name{get;set;}="";public string Birth{get;set;}="";public string Relationship{get;set;}="";public RelativeEntry Copy()=>new(){Name=Name,Birth=Birth,Relationship=Relationship};}
public sealed class ExtendedEvidence
{
    public string TranscriptName{get;set;}="";public string TranscriptBirth{get;set;}="";
    public string TranscriptSex{get;set;}="";public string TranscriptBirthplace{get;set;}="";public string TranscriptEthnicity{get;set;}="";
    public SchoolYear[] Years{get;set;}=[new(),new(),new()];
    // Old snapshots must replay their original checklist, even when a certificate was missing.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ComparePresentCertificatesOnly{get;set;}
    public bool HasFamilyCertificate{get;set;}
    public bool HasMeritCertificate{get;set;}
    public string FamilyMartyr{get;set;}="";public string MeritMartyr{get;set;}="";
    public string FamilyReference{get;set;}="";public string MeritReference{get;set;}="";
    public List<RelativeEntry> Relatives{get;set;}=new();
    public bool RelationshipReviewed{get;set;}
    public bool HasIelts{get;set;}
    public string IeltsName{get;set;}="";public string IeltsBirth{get;set;}="";public string IeltsIdentity{get;set;}="";public string IeltsTrf{get;set;}="";public decimal? IeltsBand{get;set;}
    public bool HasOtherCertificate{get;set;}
    public string OtherCertificateName{get;set;}="";
    public bool OtherCertificateReviewed{get;set;}
    public void ValidateShape()
    {
        if(Years is null || Years.Length!=3 || Relatives is null)throw new ArgumentException("Dữ liệu chứng từ sai cấu trúc.");
        foreach(var y in Years) { if(y is null)throw new ArgumentException("Thiếu năm học trong dữ liệu chứng từ."); y.ValidateShape(); }
        foreach(var relative in Relatives)if(relative is null)throw new ArgumentException("Danh sách thân nhân có dòng không hợp lệ.");
    }
    public ExtendedEvidence Copy(){var e=(ExtendedEvidence)MemberwiseClone();e.Years=new SchoolYear[Years.Length];for(int i=0;i<Years.Length;i++)e.Years[i]=Years[i].Copy();e.Relatives=new();foreach(var r in Relatives)e.Relatives.Add(r.Copy());return e;}
}
public static class ExamDocumentVerifier
{
    private static string Norm(string s)=>string.Join(" ",(s??"").Normalize(NormalizationForm.FormC).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    private static string ResultLabel(string s)=>Norm(s) switch {"T"=>"TỐT","K"=>"KHÁ","Đ"=>"ĐẠT","CĐ"=>"CHƯA ĐẠT",var x=>x};
    private static string Latin(string s){var b=new StringBuilder();foreach(char c in Norm(s).Normalize(NormalizationForm.FormD))if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)b.Append(c=='Đ'?'D':c);return b.ToString();}
    public static DocumentCheck Compare(Applicant a, ReviewDocuments docs){var d=a.Registration!;var f=d.Form2026!;var e=docs.Extended;var items=new List<CheckItem>();
        void Check(string id,string x,string y,bool ok)=>items.Add(new(ReviewFields.StorageName(id),x,y,ok));
        void Text(string id,string x,string y)=>Check(id,x,y,!string.IsNullOrWhiteSpace(x)&&Norm(x)==Norm(y));
        void Optional(string id,string x,string y){if(!string.IsNullOrWhiteSpace(x))Text(id,x,y);}
        void Mark(string id,decimal? x,decimal? y){if(x.HasValue||y.HasValue)Check(id,x?.ToString()??"Không khai",y?.ToString()??"Thiếu",y is >=0 and <=10&&x==y);}
        if(docs.Transcript is null||e is null||e.Years.Length!=3)Check("record.required","Bắt buộc 3 năm","Thiếu",false);
        else
        {
            Text("cover.name",a.Name,e.TranscriptName);
            Text("cover.birth",d.BirthDate,e.TranscriptBirth);
            Text("cover.sex",f.Sex,e.TranscriptSex);
            Optional("cover.place",f.Birthplace,e.TranscriptBirthplace);
            Optional("cover.ethnicity",f.Ethnicity,e.TranscriptEthnicity);
            for(int i=0;i<3;i++)
            {
                var x=f.Years[i];var y=e.Years[i];string p=$"year.{10+i}.";
                Text(p+"school",x.School,y.School);
                Check(p+"period",SchoolYear.FullYear,$"Phiếu: {x.Period}; Học bạ: {y.Period}",x.Period==SchoolYear.FullYear&&y.Period==SchoolYear.FullYear);
                if(x.Period!=SchoolYear.FullYear||y.Period!=SchoolYear.FullYear)continue;
                Check(p+"academic",x.Academic,y.Academic,!string.IsNullOrWhiteSpace(x.Academic)&&ResultLabel(x.Academic)==ResultLabel(y.Academic));
                Check(p+"conduct",x.Conduct,y.Conduct,!string.IsNullOrWhiteSpace(x.Conduct)&&ResultLabel(x.Conduct)==ResultLabel(y.Conduct));
                if(y.Marks.Length!=10){Check(p+"marks","10 cột","Sai cấu trúc",false);continue;}
                for(int j=0;j<10;j++)Mark(p+ReviewFields.SubjectKey(j),x.Marks[j],y.Marks[j]);
            }
        }
        if(d.Priority==RegistrationRules.FamilyPriority){
            Check("family.certificate","Có",e?.HasFamilyCertificate==true?"Có":"Thiếu",e?.HasFamilyCertificate==true);
            Check("family.merit","Có",e?.HasMeritCertificate==true?"Có":"Thiếu",e?.HasMeritCertificate==true);
            if(e is not null){
                if(!e.ComparePresentCertificatesOnly || (e.HasFamilyCertificate && e.HasMeritCertificate))
                {
                    Text("family.name",e.FamilyMartyr,e.MeritMartyr);
                    Optional("family.reference",e.FamilyReference,e.MeritReference);
                }
                bool match=false;foreach(var r in e.Relatives){if(!string.IsNullOrWhiteSpace(r.Relationship)&&Norm(a.Name)==Norm(r.Name)&&(r.Birth==d.BirthDate||(d.BirthDate.Length>=4&&r.Birth==d.BirthDate[..4])))match=true;}Check("family.relatives",a.Name+" / "+d.BirthDate,match?"Có dòng tương ứng":"Không thấy dòng phù hợp",match);Check("family.confirm","Đã rà soát",e.RelationshipReviewed?"Đã rà soát":"Chưa",e.RelationshipReviewed);}}
        else if(d.Priority!=RegistrationRules.NoPriority){Check("priority.other","Cần quy tắc và chứng từ riêng","Chưa hỗ trợ mẫu này",false);}
        if(f.LanguageCertificate=="IELTS"){
            Check("ielts.report","Có",e?.HasIelts==true?"Có":"Thiếu",e?.HasIelts==true);
            if(e is not null&&e.HasIelts){Check("ielts.name",a.Name,e.IeltsName,Latin(a.Name)==Latin(e.IeltsName));Text("ielts.birth",d.BirthDate,e.IeltsBirth);Text("ielts.identity",f.Identity,e.IeltsIdentity);Check("ielts.overall",f.IeltsBand?.ToString()??"",e.IeltsBand?.ToString()??"Thiếu",f.IeltsBand.HasValue&&f.IeltsBand==e.IeltsBand);Check("ielts.trf","Có số",e.IeltsTrf,!string.IsNullOrWhiteSpace(e.IeltsTrf));}}
        else if(f.LanguageCertificate=="Khác")Check("language.other",f.OtherCertificate,e?.OtherCertificateName??"Thiếu",e?.HasOtherCertificate==true&&e.OtherCertificateReviewed&&!string.IsNullOrWhiteSpace(f.OtherCertificate)&&Norm(f.OtherCertificate)==Norm(e.OtherCertificateName));
        return new(items.ToArray());
    }
}
