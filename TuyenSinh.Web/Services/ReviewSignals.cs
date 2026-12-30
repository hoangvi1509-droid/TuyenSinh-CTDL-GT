using System.Globalization;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed record ReviewSignal(string Rule,string Item,string Evidence,string Next);

/// <summary>Observations for the assigned officer. No risk score or decision is persisted.</summary>
public static class ReviewSignals
{
    public static List<ReviewSignal> Inspect(Applicant file,IReadOnlyList<StoredDocument> docs,
        IReadOnlyList<ReviewRound> rounds)
    {
        var signals=new List<ReviewSignal>();
        if(file.Registration is not { } registration)return signals;
        var form=registration.Form2026;
        foreach(var item in PortalChecklist.Build(file,docs))
        {
            if(!item.HasCurrent)
                signals.Add(new(item.HasOlder?"previous":"missing",item.Kind,
                    item.HasOlder?$"Chỉ có tệp của phiên bản trước, chưa có ở lần nộp {file.Revision}.":$"Chưa thấy tệp loại này ở lần nộp {file.Revision}.",
                    "Mở mục giấy tờ, kiểm tra tệp gộp hoặc chọn nhầm loại trước khi yêu cầu bổ sung."));
        }
        var current=docs.Where(d=>d.ApplicantId==file.Id && d.Revision==file.Revision);
        foreach(var group in current.GroupBy(d=>d.Name.Trim(),StringComparer.OrdinalIgnoreCase))
        {
            if(group.Count()<2)continue;
            signals.Add(new("namesake",group.Key,"Nhiều tệp cùng tên · "+string.Join(", ",group.Select(d=>"#"+d.Id)),
                "Mở đúng mã tệp để kiểm tra từng trang trước khi chọn căn cứ."));
        }
        if(form is not null)
        {
            if(DateOnly.TryParseExact(registration.BirthDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var birth)
                && int.TryParse(form.GraduationYear,out int graduation) && graduation<=birth.Year)
                signals.Add(new("timeline","Năm tốt nghiệp",$"Năm sinh {birth.Year}, năm tốt nghiệp {graduation}.",
                    "So ngày sinh trên bìa học bạ với năm tốt nghiệp đã khai."));
            for(int i=0;i<form.Years.Length;i++)
            {
                var y=form.Years[i];
                if(y.Period!=SchoolYear.FullYear)continue;
                for(int j=0;j<Exam2026.Subjects.Length;j++)
                {
                    if(y.Term1Marks[j] is not decimal first || y.Term2Marks[j] is not decimal second ||
                       y.Marks[j] is not decimal annual || y.ReassessmentMarks[j].HasValue)continue;
                    if(annual>=Math.Min(first,second) && annual<=Math.Max(first,second))continue;
                    signals.Add(new("term-range",$"Lớp {10+i} · {Exam2026.Subjects[j]}",
                        $"HK I {first:0.##}, HK II {second:0.##}, cả năm {annual:0.##}. Điểm cả năm nằm ngoài khoảng giữa hai học kỳ.",
                        "Kiểm tra cột cả năm và kết quả đánh giá lại trên bản gốc. Không tự tính lại điểm."));
                }
            }
        }
        var recent=rounds.Where(r=>r.ApplicantId==file.Id && r.Revision<=file.Revision).OrderByDescending(r=>r.Sequence).Take(2).ToArray();
        if(recent.Length==2)
        {
            foreach(var issue in recent[0].Items.Where(x=>!x.Matches))
                if(recent[1].Items.Any(x=>x.Field==issue.Field && !x.Matches))
                    signals.Add(new("repeat",issue.Caption,$"Từng lệch ở cả lần #{recent[1].Sequence} và #{recent[0].Sequence}.",
                        "So với bản mới. Kết quả các lần trước không tự áp dụng cho lần này."));
        }
        return signals;
    }
}
