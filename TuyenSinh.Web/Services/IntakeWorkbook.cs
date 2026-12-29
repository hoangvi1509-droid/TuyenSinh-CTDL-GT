using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Small three-sheet Office Open XML workbook. Text always uses inlineStr, never formulas.</summary>
internal static class IntakeWorkbook
{
    private const string SheetNs="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly Encoding Utf8=new UTF8Encoding(false);

    internal static byte[] Create(IntakeReport report)
    {
        return WriteWorkbook("Lỗi theo mục","Hồ sơ",zip=>
        {
            var summary=new List<object?[]>
            {
                new object?[]{"Chỉ tiêu","Giá trị","Cách đọc"},
                new object?[]{"Đợt tuyển sinh",report.Intake.Name,"Dữ liệu mô phỏng"},
                new object?[]{"Giờ lập",report.Generated.ToOffset(Intake.Vietnam).ToString("dd/MM/yyyy HH:mm:ss"),"Giờ Việt Nam (UTC+7)"},
                new object?[]{"Bản lưu",report.Version,"Phiên bản kho của đợt"},
                new object?[]{"Tổng hồ sơ",report.Total,"Bao gồm cả hồ sơ lưu trữ"},
                new object?[]{"Hồ sơ từng thẩm định",report.UniqueReviewed,"Mỗi mã tính một lần"},
                new object?[]{"Lượt thẩm định",report.Reviews,"Gồm cả lần đầu và các lần thẩm định lại"},
                new object?[]{"Lượt thẩm định lại",report.Rechecks,"Từ lượt thứ hai của từng mã hồ sơ"}
            };
            foreach(var item in report.Outcomes)
                summary.Add([Labels.Status(item.Status),item.Count,"Trạng thái hiện tại"]);
            Sheet(zip,1,[30,45,58],summary);
            var issues=new List<object?[]>{new object?[]{"Mã mục","Nội dung đối chiếu","Số lần chưa khớp"}};
            foreach(var row in report.Issues)issues.Add([row.Id,row.Caption,row.Count]);
            Sheet(zip,2,[30,65,24],issues);
            var files=new List<object?[]>{new object?[]{"Mã hồ sơ","Phiên bản phiếu","Trạng thái hiện tại","Lượt thẩm định","Số mục sai ở lần kiểm tra gần nhất"}};
            foreach(var row in report.Applications)files.Add([row.Code,row.Revision,Labels.Status(row.Status),row.Reviews,row.LatestIssues]);
            Sheet(zip,3,[34,20,26,20,41],files);
        });
    }

    internal static byte[] WriteWorkbook(string second,string third,Action<ZipArchive> writeSheets)
    {
        using var memory=new MemoryStream();
        using(var zip=new ZipArchive(memory,ZipArchiveMode.Create,true))
        {
            Part(zip,"[Content_Types].xml","""
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                  <Override PartName="/xl/worksheets/sheet2.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                  <Override PartName="/xl/worksheets/sheet3.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);
            Part(zip,"_rels/.rels",$"""
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="{Rel}/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            Part(zip,"xl/workbook.xml",$"""
                <workbook xmlns="{SheetNs}" xmlns:r="{Rel}">
                  <sheets>
                    <sheet name="Tổng hợp" sheetId="1" r:id="rId1"/>
                    <sheet name="{second}" sheetId="2" r:id="rId2"/>
                    <sheet name="{third}" sheetId="3" r:id="rId3"/>
                  </sheets>
                </workbook>
                """);
            Part(zip,"xl/_rels/workbook.xml.rels",$"""
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="{Rel}/worksheet" Target="worksheets/sheet1.xml"/>
                  <Relationship Id="rId2" Type="{Rel}/worksheet" Target="worksheets/sheet2.xml"/>
                  <Relationship Id="rId3" Type="{Rel}/worksheet" Target="worksheets/sheet3.xml"/>
                  <Relationship Id="rId4" Type="{Rel}/styles" Target="styles.xml"/>
                </Relationships>
                """);
            Part(zip,"xl/styles.xml",$"""
                <styleSheet xmlns="{SheetNs}">
                  <fonts count="2">
                    <font><sz val="11"/><color rgb="FF173452"/><name val="Calibri"/></font>
                    <font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
                  </fonts>
                  <fills count="4"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill>
                    <fill><patternFill patternType="solid"><fgColor rgb="FF0B315F"/><bgColor indexed="64"/></patternFill></fill>
                    <fill><patternFill patternType="solid"><fgColor rgb="FFEAF3F8"/><bgColor indexed="64"/></patternFill></fill>
                  </fills>
                  <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
                  <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
                  <cellXfs count="3">
                    <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                    <xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1" applyAlignment="1"><alignment vertical="center"/></xf>
                    <xf numFmtId="0" fontId="0" fillId="3" borderId="0" xfId="0" applyFill="1"/>
                  </cellXfs>
                  <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
                </styleSheet>
                """);

            writeSheets(zip);
        }
        return memory.ToArray();
    }

    private static void Part(ZipArchive archive,string path,string xml)
    {
        using var writer=new StreamWriter(archive.CreateEntry(path).Open(),Utf8);
        writer.Write(xml);
    }

    internal static void Sheet(ZipArchive zip,int number,int[] widths,List<object?[]> rows)
    {
        using var stream=zip.CreateEntry($"xl/worksheets/sheet{number}.xml").Open();
        using var xml=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=Utf8});
        void Start(string tag)=>xml.WriteStartElement(tag,SheetNs);
        void Attr(string key,object value)=>xml.WriteAttributeString(key,Convert.ToString(value,CultureInfo.InvariantCulture));
        void End()=>xml.WriteEndElement();
        Start("worksheet");
        Start("sheetViews");Start("sheetView");Attr("workbookViewId",0);
        Start("pane");Attr("ySplit",1);Attr("topLeftCell","A2");Attr("activePane","bottomLeft");Attr("state","frozen");
        End();End();End();
        Start("cols");
        for(int col=0;col<widths.Length;col++)
        {
            Start("col");Attr("min",col+1);Attr("max",col+1);Attr("width",widths[col]);Attr("customWidth",1);End();
        }
        End();Start("sheetData");
        for(int i=0;i<rows.Count;i++)
        {
            var values=rows[i];
            Start("row");Attr("r",i+1);Attr("ht",i==0?25:19);Attr("customHeight",1);
            for(int j=0;j<values.Length;j++)
            {
                Start("c");Attr("r",$"{(char)('A'+j)}{i+1}");Attr("s",i==0?1:i%2==1?2:0);
                if(values[j] is string text)
                {
                    Attr("t","inlineStr");Start("is");Start("t");xml.WriteString(text);End();End();
                }
                else if(values[j] is object n)
                {
                    Attr("t","n");Start("v");xml.WriteString(Convert.ToString(n,CultureInfo.InvariantCulture));End();
                }
                End();
            }
            End();
        }
        End();
        if(rows.Count>1){Start("autoFilter");Attr("ref",$"A1:{(char)('A'+widths.Length-1)}{rows.Count}");End();}
        End();
    }
}
