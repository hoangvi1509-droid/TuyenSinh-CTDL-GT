using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
/// <summary>Đọc ảnh học bạ bằng Tesseract trên máy: tiêu đề một dòng, bảng kẻ ô, ảnh nghiêng và lượt chạy thật.</summary>
[TestClass]
public class LocalTesseractTests
{
    private static readonly decimal[] Expected = [8.5m, 7.7m, 8.2m, 7.4m, 7.1m, 8.7m, 8.0m, 9.3m, 9.5m, 8.8m];
    /// <summary>Tesseract đọc nhầm "7,4" của Sinh học thành "1,4" với độ tin cậy 82%. Yêu cầu: đủ 10 môn, và ô nào sai thì phải được tô đỏ.</summary>
    private static void CheckRuled(AutoFillResult r)
    {
        Assert.AreEqual(Expected.Length, r.Fields.Count); int wrong = 0;
        for (int i = 0; i < Expected.Length; i++)
        {
            var f = r.Fields.Single(x => x.Key == $"12:mark-{i}");
            if (decimal.Parse(f.Value, System.Globalization.CultureInfo.InvariantCulture) == Expected[i]) continue;
            wrong++; Assert.IsTrue(f.Uncertain, $"{f.Label} đọc sai ({f.Value}) nhưng không được tô đỏ.");
        }
        Assert.IsTrue(wrong <= 1, $"{wrong} môn đọc sai.");
    }
    private static string W(int x, int y, string text, int line, int confidence = 95, int width = 40) => $"5\t1\t1\t1\t{line}\t1\t{x}\t{y}\t{width}\t20\t{confidence}\t{text}\n";
    private static string Header(string one, string two) => W(400, 20, "HK", 1) + W(445, 20, one, 1, 40, 10) + W(500, 20, "HK", 1) + W(545, 20, two, 1, 40, 15) + W(600, 20, "Cả", 1) + W(645, 20, "năm", 1);
    private static string Row(string subject, int y, int line, string mark) => W(100, y, subject, line) + W(400, y, "7.0", line) + W(500, y, "8.0", line) + W(620, y, mark, line);
    private static LocalOcrService Service(string? exe = null) => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ocr:Tesseract"] = exe }).Build());

    private sealed class DiskFile(string path) : IBrowserFile
    {
        public string Name => Path.GetFileName(path); public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch; public long Size => new FileInfo(path).Length; public string ContentType => "image/png";
        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) => File.OpenRead(path);
    }

    [TestMethod] public void OneLineHeadersWorkEvenWhenRomanNumeralsAreMisread()
    {
        foreach (var (one, two) in new[] { ("I", "II"), ("l", "IT"), ("I", "I") })
        {
            var r = GradeTableOcr.ExtractAnnualTable(Header(one, two) + Row("Toán", 100, 2, "7.7"));
            Assert.AreEqual("7.7", r.Single(s => s.Key == "full-0").Value);
            Assert.AreEqual("7.0", r.Single(s => s.Key == "t1-0").Value); Assert.AreEqual("8.0", r.Single(s => s.Key == "t2-0").Value);
        }
    }
    [TestMethod] public void ThreeSemesterHeadersAreRejected()
        => Assert.AreEqual(0, GradeTableOcr.ExtractAnnualTable(W(300, 20, "HK", 1) + Header("I", "II") + Row("Toán", 100, 2, "7.7")).Count);
    [TestMethod] public void SubjectAllowsOneWrongLetterButNotAnAmbiguousOrOtherSubject()
    {
        string h = Header("I", "II");
        Assert.AreEqual("full-1", GradeTableOcr.ExtractAnnualTable(h + Row("Vật-lý", 100, 2, "7.7"))[^1].Key);
        Assert.AreEqual(0, GradeTableOcr.ExtractAnnualTable(h + Row("Tinhhọc", 100, 2, "7.7")).Count); // cách Tin học và Sinh học một ký tự
        Assert.AreEqual(0, GradeTableOcr.ExtractAnnualTable(h + Row("Ngoạingữ2", 100, 2, "7.7")).Count);
        Assert.AreEqual(0, GradeTableOcr.ExtractAnnualTable(h + Row("GDCD", 100, 2, "7.7")).Count);
    }
    [TestMethod] public void RuledTiltedTableFixtureReadsAllAnnualMarks()
    {
        var r = TranscriptAutoFill.FromLocalOcr(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Bang_KeO_gia_lap.tsv")), 12, 0.85);
        CheckRuled(r);
    }
    [TestMethod] public void RepeatedScoreFlagsOnlyTheDoubtfulCell()
    {
        var r = TranscriptAutoFill.FromLocalOcr(Header("I", "II") + Row("Toán", 100, 2, "7.7") + W(100, 150, "Tin học", 3) + W(620, 150, "7.7", 3, 65), 12, 0.85);
        Assert.AreEqual(2, r.Fields.Count);
        // Confidence follows the cell's position, so an equal mark in another row cannot hide or spread the doubt.
        Assert.IsFalse(r.Fields.Single(f => f.Key == "12:mark-0").Uncertain);
        Assert.IsTrue(r.Fields.Single(f => f.Key != "12:mark-0").Uncertain);
    }
    [TestMethod] public async Task MissingProgramGivesAPlainMessage()
    {
        var service = Service(Path.Combine(AppContext.BaseDirectory, "khong-co", "tesseract.exe")); Assert.IsFalse(service.Available);
        var e = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.ReadAsync(new DiskFile(Path.Combine(AppContext.BaseDirectory, "Bang_KeO_gia_lap.png")), 1, CancellationToken.None));
        StringAssert.Contains(e.Message, "Chưa tìm thấy Tesseract");
    }
    /// <summary>Chạy Tesseract thật với gói ngôn ngữ đi kèm. Máy không cài (ví dụ CI) thì bỏ qua.</summary>
    [TestMethod] public async Task InstalledTesseractReadsDemoImages()
    {
        var service = Service(); if (!service.Available) return;
        var fill = new TranscriptAutoFill(new ConfigurationBuilder().Build(), service, new HttpClient());
        var ruled = await fill.ReadAsync(new DiskFile(Path.Combine(AppContext.BaseDirectory, "Bang_KeO_gia_lap.png")), 12, false, CancellationToken.None);
        CheckRuled(ruled);
        var plain = await fill.ReadAsync(new DiskFile(Path.Combine(AppContext.BaseDirectory, "Bang_CaNam_gia_lap.png")), 11, false, CancellationToken.None);
        CollectionAssert.AreEquivalent(new[] { "11:mark-0", "11:mark-1", "11:mark-8" }, plain.Fields.Select(f => f.Key).ToArray());
        var semester = await service.ReadAsync(new DiskFile(Path.Combine(AppContext.BaseDirectory, "Bang_HKI_gia_lap.png")), 1, CancellationToken.None);
        Assert.AreEqual(3, GradeTableOcr.ExtractSemesterReport(semester.Tsv).Count);
    }
}
