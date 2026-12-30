namespace TuyenSinh.Core;

public sealed record StudyTrack(string Code,string Title,int Seats,decimal Floor)
{
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(Code) || Code.Length>16 ||
           Code.Any(c=>!(char.IsAsciiLetterUpper(c)||char.IsAsciiDigit(c)||c=='-')))
            throw new ArgumentException("Mã ngành gồm 1–16 chữ cái A–Z, chữ số hoặc dấu gạch ngang.");
        if(string.IsNullOrWhiteSpace(Title) || Title.Length>100 || Title.Any(char.IsControl))
            throw new ArgumentException("Nhập tên ngành dài 1–100 ký tự.");
        if(Seats is <0 or >10000)throw new ArgumentException("Chỉ tiêu phải từ 0 đến 10.000.");
        AdmissionCriteria.CheckMark(Floor,30);
    }
}

public sealed record AdmissionPlan(long Version,AdmissionCriteria Criteria,bool Locked,StudyTrack[] Tracks)
{
    public const int MaxTracks=20;
    public void Validate()
    {
        Criteria.Validate();
        if(Tracks.Length is <1 or >MaxTracks)throw new ArgumentException($"Thiết lập từ 1 đến {MaxTracks} ngành.");
        for(int i=0;i<Tracks.Length;i++)
        {
            Tracks[i].Validate();
            for(int j=0;j<i;j++)
                if(Tracks[i].Code==Tracks[j].Code)throw new ArgumentException("Trùng mã ngành "+Tracks[i].Code+".");
        }
    }

    public void CheckChoices(string[] codes)
    {
        if(codes.Length>3)throw new ArgumentException("Chọn tối đa ba nguyện vọng.");
        for(int i=0;i<codes.Length;i++)
        {
            var course=Array.Find(Tracks,x=>x.Code==codes[i]);
            if(course is null || course.Seats==0)throw new ArgumentException("Ngành không có trong đợt hoặc đã dừng nhận.");
            for(int j=0;j<i;j++)
                if(codes[j]==codes[i])throw new ArgumentException("Các nguyện vọng phải khác nhau.");
        }
    }
}

public sealed record StudyChoices(string ApplicantId,int Revision,long Version,string[] Codes);
