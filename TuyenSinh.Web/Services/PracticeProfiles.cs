using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Two synthetic practice cases. Never derives a session, receipt or OTP from a preset.</summary>
public enum PracticeCase { MinhAnh, NgocLinh }

public static class PracticeProfiles
{
    private static readonly decimal[][] Scores =
    [
        [8m, 8.5m, 9m, 8.1m, 7.8m, 8m, 7.9m, 8.5m, 9m, 8.5m],
        [8.2m, 8.5m, 9m, 8.3m, 8m, 8.2m, 8.1m, 8.7m, 9.2m, 8.7m],
        [8.4m, 8.5m, 9m, 8.5m, 8.2m, 8.4m, 8.3m, 9m, 9.5m, 9m]
    ];

    public static CandidateDraft Create(PracticeCase sample, string applicantId)
    {
        bool a = sample == PracticeCase.MinhAnh;
        var form = Exam2026.Sample();
        form.Identity = a ? "CC-MAU-01" : "CC-MAU-02";
        form.ExamNumber = "SBD-MAU-" + applicantId;
        form.Height = a ? 160 : 162;
        form.Weight = a ? 50 : 52;
        form.LanguageCertificate = "IELTS";
        form.IeltsBand = a ? 6.5m : 7m;
        form.Declaration = false;
        for (int i = 0; i < Scores.Length; i++)
            for (int j = 0; j < Scores[i].Length; j++)
                form.Years[i].Marks[j] = Scores[i][j];
        return new(a ? "Nguyễn Minh Anh" : "Trần Ngọc Linh", a ? "2008-01-01" : "2008-03-15",
            form.Combination, RegistrationRules.FamilyPriority, form, 1);
    }

    public static PracticeCase? Identify(Applicant applicant)
    {
        if (applicant.Registration is not { Form2026: Exam2026 f } registration ||
            registration.Priority != RegistrationRules.FamilyPriority || f.LanguageCertificate != "IELTS" ||
            f.ExamNumber != "SBD-MAU-" + applicant.Id) return null;
        return (applicant.Name, f.Identity) switch
        {
            ("Nguyễn Minh Anh", "CC-MAU-01") => PracticeCase.MinhAnh,
            ("Trần Ngọc Linh", "CC-MAU-02") => PracticeCase.NgocLinh,
            _ => null
        };
    }

    // Fixed resources only. Neither a file name nor a path comes from the browser.
    private static readonly string[] Files =
    [
        "01_Bia_hoc_ba.png", "02_Hoc_ba_lop_10.png", "03_Hoc_ba_lop_11.png",
        "04_Hoc_ba_lop_12.png", "05_Chung_nhan_gia_dinh_liet_si.png",
        "06_Danh_sach_than_nhan.png", "07_Bang_To_quoc_ghi_cong.png", "08_IELTS.png"
    ];

    public static IEnumerable<(string Kind, string Name, byte[] Bytes)> Pictures(PracticeCase sample)
    {
        for (int i = 0; i < Files.Length; i++)
        {
            if (i == 4 && sample == PracticeCase.NgocLinh) continue;
            string file = (sample == PracticeCase.MinhAnh ? "A_" : "B_") + Files[i];
            using var stream = typeof(PracticeProfiles).Assembly.GetManifestResourceStream("Practice." + file)
                ?? throw new InvalidOperationException("Thiếu ảnh mẫu " + file);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            yield return (SqliteWorkspaceStore.Kinds[i], file, copy.ToArray());
        }
    }
}
