using System.Globalization;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record CorrectionRow(CheckItem Item,CorrectionTarget Target,string? Previous,string? Current,bool CanRestore)
{
    public bool Comparable=>Previous is not null && Current is not null;
    public bool Changed=>Comparable && Previous!=Current;
    public string State=>!Comparable?"document":Changed?"changed":"kept";
}

/// <summary>Compare only flagged fields with the last submitted revision. Evidence is read-only.</summary>
public static class CorrectionProgress
{
    private static readonly CultureInfo Vi=CultureInfo.GetCultureInfo("vi-VN");
    private static string Number(decimal? value)=>value?.ToString("G29",Vi)??"Chưa khai";
    private static string Text(string value)=>string.Join(" ",value.Normalize().Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));

    private static bool Score(string? id,out int year,out int subject)
    {
        for(year=0;year<3;year++)
        {
            if(id is null || !id.StartsWith($"year.{10+year}.",StringComparison.Ordinal))continue;
            for(subject=0;subject<Exam2026.Subjects.Length;subject++)
                if(id==$"year.{10+year}."+ReviewFields.SubjectKey(subject))return true;
        }
        subject=-1;
        return false;
    }

    private static string? Read(string? id,CandidateDraft draft)
    {
        var form=draft.Exam;
        if(Score(id,out int i,out int j))return Number(form.Years[i].Marks[j]);
        for(int k=0;k<3;k++)
        {
            string prefix=$"year.{k+10}.";
            if(id is null || !id.StartsWith(prefix,StringComparison.Ordinal))continue;
            var year=form.Years[k];
            return id[prefix.Length..] switch
            {
                "school"=>Text(year.School),"academic"=>Text(year.Academic),"conduct"=>Text(year.Conduct),
                "period"=>year.Period,_=>null
            };
        }
        return id switch
        {
            "cover.name" or "ielts.name"=>Text(draft.Name),
            "cover.birth" or "ielts.birth"=>Text(draft.Birth),
            "cover.sex"=>Text(form.Sex),"cover.place"=>Text(form.Birthplace),"cover.ethnicity"=>Text(form.Ethnicity),
            "family.certificate" or "priority.other"=>draft.Priority,
            "ielts.identity"=>Text(form.Identity),
            "ielts.overall"=>form.LanguageCertificate=="IELTS"?Number(form.IeltsBand):form.LanguageCertificate,
            "ielts.report"=>form.LanguageCertificate,
            "language.other"=>form.LanguageCertificate=="Khác"?"Khác · "+Text(form.OtherCertificate):form.LanguageCertificate,
            _=>null
        };
    }

    public static List<CorrectionRow> Compare(ReviewRound round,Applicant original,CandidateDraft draft)
    {
        if(round.ApplicantId!=original.Id || round.Revision!=original.Revision)
            throw new ArgumentException("Hãy mở đúng phiên bản hồ sơ được yêu cầu bổ sung.");
        CandidateDraft? saved=original.Registration is {Form2026:Exam2026 exam} d
            ?new(original.Name,d.BirthDate,original.Group,d.Priority,exam,1):null;
        var rows=new List<CorrectionRow>();
        foreach(var item in round.Items)
        {
            if(item.Matches)continue;
            string? id=item.FieldId;
            var target=CorrectionGuide.For(item.Field);
            string? before=saved is null?null:Read(id,saved);
            string? now=Read(id,draft);
            if(id=="ielts.overall" && draft.Exam.LanguageCertificate!="IELTS")
                target=CorrectionGuide.ForId("ielts.report");
            bool canRestore=saved is not null && before!=now &&
                ((Score(id,out int i,out _) && saved.Exam.Years[i].Period==SchoolYear.FullYear &&
                  draft.Exam.Years[i].Period==SchoolYear.FullYear) ||
                 (id=="ielts.overall" && draft.Exam.LanguageCertificate=="IELTS" && saved.Exam.LanguageCertificate=="IELTS"));
            rows.Add(new(item,target,before,now,canRestore));
        }
        return rows;
    }

    /// <summary>Restore a single numeric cell only if it still has the value shown when clicked.</summary>
    public static bool RestoreNumber(ReviewRound round,Applicant original,CandidateDraft draft,CorrectionRow shown)
    {
        if(!shown.CanRestore || !Compare(round,original,draft).Contains(shown))return false;
        var saved=original.Registration!.Form2026!;
        if(Score(shown.Item.FieldId,out int i,out int j))
            draft.Exam.Years[i].Marks[j]=saved.Years[i].Marks[j];
        else if(shown.Item.FieldId=="ielts.overall")draft.Exam.IeltsBand=saved.IeltsBand;
        else return false;
        draft.Exam.Declaration=false;
        return true;
    }
}
