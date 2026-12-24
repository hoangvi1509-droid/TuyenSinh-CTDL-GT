using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using System.Text;

namespace TuyenSinh.Web.Services;

/// <summary>Imports exactly two synthetic text columns. Workbooks are read with bounded XML;
/// formulas/macros are not executed, external relationships are not followed.</summary>
public static class CandidateRosterImport
{
    public const int MaxUpload=512*1024;
    private const int XmlLimit=1024*1024;
    private static readonly XNamespace Ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    public const string Template="CCCD_MAU,DIEN_THOAI_MAU\r\nCC-MAU-01,0900000001\r\nCC-MAU-02,0900000002\r\n";
    public static IReadOnlyList<ApprovedCandidate> ParseText(string input)
    {
        if(input.Length>MaxUpload)throw new ArgumentException("Danh sách vượt giới hạn.");
        var rows=new List<string[]>();
        using var reader=new StringReader(input.TrimStart('\uFEFF'));
        while(reader.ReadLine() is string line)
        {
            if(string.IsNullOrWhiteSpace(line))continue;
            char sep=line.Contains('\t')?'\t':line.Contains(';')?';':',';
            rows.Add(line.Split(sep).Select(x=>x.Trim().Trim('"')).ToArray());
            if(rows.Count>SqliteWorkspaceStore.RosterLimit+1)throw new ArgumentException("Quá 500 dòng.");
        }
        return Validate(rows);
    }
    public static async Task<IReadOnlyList<ApprovedCandidate>> ParseFile(IFormFile file,CancellationToken ct)
    {
        if(file.Length is <=0 or >MaxUpload)throw new ArgumentException("Chọn tệp CSV/XLSX tối đa 512 KB.");
        string ext=Path.GetExtension(file.FileName).ToLowerInvariant();
        await using var src=file.OpenReadStream();
        if(ext==".csv" || ext==".tsv")
        {
            using var reader=new StreamReader(src,new UTF8Encoding(false,true),true);
            return ParseText(await reader.ReadToEndAsync(ct));
        }
        if(ext!=".xlsx")throw new ArgumentException("Chỉ hỗ trợ CSV, TSV và XLSX.");
        using var mem=new MemoryStream();await src.CopyToAsync(mem,ct);mem.Position=0;
        using var zip=new ZipArchive(mem,ZipArchiveMode.Read);
        if(zip.Entries.Count>128 || zip.Entries.Any(e=>e.FullName.EndsWith("vbaProject.bin",StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Workbook không hợp lệ.");
        var shared=zip.GetEntry("xl/sharedStrings.xml") is ZipArchiveEntry ss?ReadXml(ss).Root!.Elements(Ns+"si").Select(x=>string.Concat(x.Descendants(Ns+"t").Select(t=>t.Value))).ToArray():Array.Empty<string>();
        var sheet=zip.GetEntry("xl/worksheets/sheet1.xml")??throw new ArgumentException("Cần sheet đầu tiên với hai cột mẫu.");
        var rows=new List<string[]>();
        foreach(var row in ReadXml(sheet).Descendants(Ns+"row"))
        {
            var cells=new string[2];bool any=false;
            foreach(var cell in row.Elements(Ns+"c"))
            {
                if(cell.Element(Ns+"f") is not null)throw new ArgumentException("Không dùng công thức Excel.");
                var type=(string?)cell.Attribute("t");
                string value=(string?)cell.Element(Ns+"v")??"";
                if(type=="s")
                {
                    if(!int.TryParse(value,out int n)||n<0||n>=shared.Length)throw new ArgumentException("Ô Excel không hợp lệ.");
                    value=shared[n];
                }
                else if(type=="inlineStr")value=string.Concat(cell.Descendants(Ns+"t").Select(t=>t.Value));
                if(string.IsNullOrWhiteSpace(value))continue;
                string reference=(string?)cell.Attribute("r")??"";
                int col=reference.Length>=2 && char.IsDigit(reference[1])?reference[0]-'A':-1;
                if(col is <0 or >1 || cells[col] is not null)throw new ArgumentException("Chỉ nhập hai cột A và B.");
                cells[col]=value.Trim();any=true;
            }
            if(any)rows.Add([cells[0]??"",cells[1]??""]);
            if(rows.Count>SqliteWorkspaceStore.RosterLimit+1)throw new ArgumentException("Quá 500 dòng.");
        }
        return Validate(rows);
    }
    private static XDocument ReadXml(ZipArchiveEntry entry)
    {
        if(entry.Length>XmlLimit)throw new ArgumentException("Nội dung workbook quá lớn.");
        using var stream=entry.Open();
        using var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=XmlLimit});
        return XDocument.Load(reader);
    }
    private static IReadOnlyList<ApprovedCandidate> Validate(List<string[]> rows)
    {
        if(rows.Count<2 || rows[0].Length!=2 || !rows[0][0].Equals("CCCD_MAU",StringComparison.OrdinalIgnoreCase)||!rows[0][1].Equals("DIEN_THOAI_MAU",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Hai tiêu đề bắt buộc: CCCD_MAU và DIEN_THOAI_MAU. Định dạng cột điện thoại là Text.");
        var result=new List<ApprovedCandidate>();var seen=new HashSet<string>(StringComparer.Ordinal);
        for(int i=1;i<rows.Count;i++)
        {
            var row=rows[i];
            if(row.Length!=2 || !SqliteWorkspaceStore.ValidApprovedCode(row[0]) || !TuyenSinh.Core.RegistrationRules.IsDemoPhone(row[1]) || !seen.Add(row[0]))
                throw new ArgumentException("Dòng "+(i+1)+" không hợp lệ hoặc trùng. Sửa toàn bộ trước khi nhập.");
            result.Add(new(row[0],row[1]));
        }
        return result;
    }
}
