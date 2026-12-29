using System.Globalization;
using System.Text.RegularExpressions;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Only the labelled classroom template is supported. OCR is never proof of identity.</summary>
public sealed record DemoIdentityCard(string Code,string Name,string Birth,string Sex,string Residence)
{
    public static DemoIdentityCard Parse(string text,string expected)
    {
        if(text.Length>4000 || Regex.IsMatch(text,@"(?:[0-9][ .-]*){12}"))
            throw new ArgumentException("Chỉ dùng căn cước mô phỏng. Hãy chọn lại ảnh mẫu.");
        string code="",name="",birth="",sex="",residence="";
        static string Once(string previous,string value)
        {
            if(previous.Length!=0)throw new ArgumentException("Một trường xuất hiện nhiều lần. Giữ một dòng cho mỗi trường rồi thử lại.");
            return value;
        }
        foreach(string line in text.Split('\n'))
        {
            int sep=line.IndexOf(':');
            if(sep<1)continue;
            string value=line[(sep+1)..].Trim();
            if(value.Length==0)continue;
            if(value.Length>180 || value.Any(char.IsControl))throw new ArgumentException("Dòng dữ liệu quá dài hoặc có ký tự không hợp lệ.");
            switch(DuplicateScreening.Fold(line[..sep]))
            {
                case "MA" or "CCCD" or "MACANCUOC" or "SO":code=Once(code,value.ToUpperInvariant());break;
                case "HOTEN" or "HOVATEN":name=Once(name,value);break;
                case "NGAYSINH":birth=Once(birth,value);break;
                case "GIOITINH":sex=Once(sex,value);break;
                case "THUONGTRU" or "NOITHUONGTRU" or "DIACHI":residence=Once(residence,value);break;
            }
        }
        if(!SqliteWorkspaceStore.ValidApprovedCode(code))throw new ArgumentException("Cần dòng Mã bắt đầu bằng CC-MAU-. Hãy xem lại văn bản.");
        if(expected.Length>0 && expected!=code)throw new ArgumentException("Mã trên ảnh khác mã của phiếu. Chưa điền thông tin nào.");
        if(name.Length>100 || name.Any(c=>!char.IsLetter(c) && c is not (' ' or '-' or '’' or '\'')))
            throw new ArgumentException("Kiểm tra họ tên đọc được trên ảnh.");
        if(birth.Length>0)
        {
            if(!DateOnly.TryParseExact(birth,["dd/MM/yyyy","yyyy-MM-dd","dd-MM-yyyy"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
                || date.Year<1900 || date>DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)))
                throw new ArgumentException("Ngày sinh chưa hợp lệ. Hãy dùng ngày/tháng/năm hoặc yyyy-MM-dd.");
            birth=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        }
        sex=DuplicateScreening.Fold(sex) switch
        {
            "NAM"=>"Nam","NU"=>"Nữ",""=>"",
            _=>throw new ArgumentException("Kiểm tra giới tính. Chỉ nhận Nam hoặc Nữ.")
        };
        return new(code,name,birth,sex,residence);
    }
}
