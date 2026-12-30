namespace TuyenSinh.Core;

/// <summary>Simulation only. Thresholds are inclusive and use the three subjects of the
/// chosen combination (three-year averages), as in <see cref="AdmissionScoring"/>.</summary>
public sealed record AdmissionCriteria(decimal MinimumTotal, decimal MinimumSubject)
{
    internal static void CheckMark(decimal value,int maximum)
    {
        if(value<0 || value>maximum || decimal.Round(value,2)!=value)
            throw new ArgumentException($"Điểm phải từ 0 đến {maximum}, tối đa hai chữ số thập phân.");
    }

    public void Validate()
    {
        CheckMark(MinimumTotal,30);
        CheckMark(MinimumSubject,10);
    }

    public Eligibility Evaluate(Applicant file)
    {
        Validate();
        var reasons=new List<string>();
        if(file.Status!=FileStatus.Verified)reasons.Add(Labels.Status(file.Status));
        if(!file.HasRankingScores)
            reasons.Add("Thiếu điểm cả năm của môn trong tổ hợp");
        else
        {
            if(file.Total<MinimumTotal)reasons.Add($"Tổng {file.Total:0.##} dưới {MinimumTotal:0.##}");
            void Subject(string name,decimal mark)
            {
                if(mark<MinimumSubject)reasons.Add($"{name} {mark:0.##} dưới {MinimumSubject:0.##}");
            }
            // Old sample files have no form; their three scores were always Toán, Vật lí, Hóa học.
            var subjects=(AdmissionScoring.Find(file.Registration?.Form2026?.Combination)??AdmissionScoring.Combinations[0]).Subjects;
            Subject(Exam2026.Subjects[subjects[0]],file.Score1);
            Subject(Exam2026.Subjects[subjects[1]],file.Score2);
            Subject(Exam2026.Subjects[subjects[2]],file.Score3);
        }
        return new(reasons.Count==0,reasons.Count==0?"Đạt điều kiện chung":string.Join(" · ",reasons));
    }
}

public sealed record Eligibility(bool Passed,string Explanation);
