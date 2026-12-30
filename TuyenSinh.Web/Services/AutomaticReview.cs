using System.Globalization;
using System.Text.RegularExpressions;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record SourceBox(int X,int Y,int Width,int Height);
public sealed record DetectedField(string Key,string Value,long File,int Page,SourceBox? Box);
public sealed record ScanFinding(CheckItem Check,string State,DetectedField[] Sources);

/// <summary>Every reported discrepancy must have a source. Absent text and conflicts remain for human review.</summary>
public static class AutomaticReview
{
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private static readonly string[] Cover=["name","birth","sex","birthplace","ethnicity"];
    private static string? Key(string mode,string key)=>mode switch
    {
        "cover" when Cover.Contains(key)=>"cover."+(key=="birthplace"?"place":key),
        "ielts" when key is "birth" or "trf"=>"ielts."+key,
        "ielts" when key=="id"=>"ielts.identity",
        "ielts" when key=="band"=>"ielts.overall",
        "family" or "merit" when key is "reference" or "martyr"=>mode+"."+key,
        _=>null
    };
    private static SourceBox? Locate(string tsv,string value)
    {
        if(tsv.Length>2_000_000)return null;
        static string Fold(string s)=>string.Concat(s.Where(char.IsLetterOrDigit)).ToUpperInvariant();
        string needle=Fold(value);
        if(needle.Length==0)return null;
        var lines=tsv.Split('\n').Select(line=>line.TrimEnd('\r').Split('\t'))
            .Where(x=>x.Length==12 && x[0]=="5").Take(3000).GroupBy(x=>string.Join(".",x.Take(5)));
        var boxes=new List<SourceBox>();
        foreach(var line in lines)
        {
            if(!Fold(string.Join(" ",line.Select(x=>x[11]))).Contains(needle))continue;
            int left=100000,top=100000,right=0,bottom=0;
            foreach(var cell in line)
            {
                if(!int.TryParse(cell[6],out var x)||!int.TryParse(cell[7],out var y)||!int.TryParse(cell[8],out var w)||!int.TryParse(cell[9],out var h)||
                   x is <0 or >50000 || y is <0 or >50000 || w is <=0 or >50000 || h is <=0 or >50000)continue;
                left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x+w);bottom=Math.Max(bottom,y+h);
            }
            if(left<right && top<bottom)boxes.Add(new(left,top,right-left,bottom-top));
        }
        return boxes.Count==1?boxes[0]:null;
    }

    public static List<DetectedField> Extract(string kind,long file,int page,LocalOcrResult data)
    {
        int index=Array.IndexOf(SqliteWorkspaceStore.Kinds,kind);
        var result=new List<DetectedField>();
        void Add(string key,string value,SourceBox? area=null)
        {
            if(!string.IsNullOrWhiteSpace(value) && value.Length<=180)
                result.Add(new(key,value,file,page,area??Locate(data.Tsv,value)));
        }
        if(index is >=1 and <=3)
        {
            int grade=index+9;
            string prefix=$"year.{grade}.";
            foreach(var cell in GradeTableOcr.AnnualCells(data.Tsv))
                Add(prefix+ReviewFields.SubjectKey(cell.Subject),cell.Mark.ToString("G29",Inv),new(cell.X,cell.Y,cell.Width,cell.Height));
            foreach(string line in data.Text.Split('\n'))
            {
                var m=Regex.Match(line.Trim(),@"^(Trường|Học tập|Rèn luyện)\s*:\s*(.+)$",RegexOptions.IgnoreCase);
                if(!m.Success)continue;
                Add(prefix+(m.Groups[1].Value.ToLowerInvariant() switch{"trường"=>"school","học tập"=>"academic",_=>"conduct"}),m.Groups[2].Value.Trim());
            }
            return result;
        }
        string mode=index switch{0=>"cover",4=>"family",6=>"merit",7=>"ielts",_=>""};
        if(mode.Length==0)return result;
        var fields=OcrEvidenceParser.Extract(data.Text,mode);
        foreach(var field in fields)
            if(Key(mode,field.Key) is string key)Add(key,field.Value);
        if(mode=="ielts" && fields.Find(x=>x.Key=="family") is { } family && fields.Find(x=>x.Key=="given") is { } given)
            Add("ielts.name",family.Value+" "+given.Value,Locate(data.Tsv,family.Value));
        return result;
    }

    public static List<ScanFinding> Compare(Applicant person,List<DetectedField> fields)
    {
        var evidence=new ExtendedEvidence{ComparePresentCertificatesOnly=true};
        var groups=fields.GroupBy(v=>v.Key).ToDictionary(g=>g.Key,g=>g.ToArray());
        var conflicts=new HashSet<string>();
        foreach(var (key,values) in groups)
        {
            if(values.Any(x=>x.Value!=values[0].Value)){conflicts.Add(key);continue;}
            Apply(evidence,values[0]);
        }
        // Expose all the relevant check rows, including unread certificates. Presence is never auto-confirmed.
        evidence.HasFamilyCertificate=evidence.HasMeritCertificate=evidence.HasIelts=true;
        var y=evidence.Years[2];
        var check=ExamDocumentVerifier.Compare(person,new(new(person.Id,evidence.TranscriptName,evidence.TranscriptBirth,y.School,0,0,0),null,evidence));
        var output=new List<ScanFinding>();
        foreach(var item in check.Items)
        {
            string id=item.FieldId??"";
            string[] keys=id switch
            {
                "family.name"=>["family.martyr","merit.martyr"],
                "family.reference"=>["family.reference","merit.reference"],
                _=>[id]
            };
            var sources=keys.Where(groups.ContainsKey).SelectMany(k=>groups[k]).ToArray();
            string state=keys.Any(conflicts.Contains)?"conflict":!keys.All(groups.ContainsKey)?"manual":item.Matches?"match":"difference";
            var display=state is "manual" or "conflict"
                ?item with{Evidence=state=="manual"?"Cần kiểm tra":"Nhiều giá trị",Matches=false}:item;
            output.Add(new(display,state,sources));
        }
        return output;
    }

    public static bool Apply(ExtendedEvidence e,DetectedField field)
    {
        string value=field.Value;
        switch(field.Key)
        {
            case "cover.name":e.TranscriptName=value;break;
            case "cover.birth":e.TranscriptBirth=value;break;
            case "cover.sex":e.TranscriptSex=value;break;
            case "cover.place":e.TranscriptBirthplace=value;break;
            case "cover.ethnicity":e.TranscriptEthnicity=value;break;
            case "family.martyr":e.FamilyMartyr=value;break;
            case "family.reference":e.FamilyReference=value;break;
            case "merit.martyr":e.MeritMartyr=value;break;
            case "merit.reference":e.MeritReference=value;break;
            case "ielts.name":e.IeltsName=value;break;
            case "ielts.birth":e.IeltsBirth=value;break;
            case "ielts.identity":e.IeltsIdentity=value;break;
            case "ielts.trf":e.IeltsTrf=value;break;
            case "ielts.overall":
                if(!decimal.TryParse(value,NumberStyles.AllowDecimalPoint,Inv,out var band)||band is <0 or >9 || band*2!=decimal.Truncate(band*2))return false;
                e.IeltsBand=band;break;
            default:
                for(int i=0;i<3;i++)
                {
                    string prefix=$"year.{10+i}.";var year=e.Years[i];
                    if(!field.Key.StartsWith(prefix,StringComparison.Ordinal))continue;
                    string key=field.Key[prefix.Length..];
                    if(key=="school"){year.School=value;return true;}
                    if(key=="academic"){year.Academic=value;return true;}
                    if(key=="conduct"){year.Conduct=value;return true;}
                    for(int j=0;j<10;j++)
                        if(key==ReviewFields.SubjectKey(j) && decimal.TryParse(value,NumberStyles.AllowDecimalPoint,Inv,out decimal score)&&score is >=0 and <=10)
                        {year.Marks[j]=score;return true;}
                }
                return false;
        }
        return true;
    }
}
