using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Text;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;
/// <summary>Transcript auto-fill: checks on AI output, the local OCR path, and the cloud request (with a fake server).</summary>
[TestClass]
public class AutoFillTests
{
    private const double T = 0.85;
    private static string Mark(string subject, string value, double conf) => $"\"{subject}\":{{\"value\":{value},\"confidence\":{conf.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}";
    private static string Reply(string kind, string grade, string marks, string extra = "")
        => "Đây là kết quả:\n{\"page_kind\":\"" + kind + "\",\"grade\":" + grade + ",\"school\":{\"value\":\"THPT Mô Phỏng\",\"confidence\":0.97},\"academic\":{\"value\":\"tốt\",\"confidence\":0.9}" + extra + ",\"marks\":{" + marks + "}}";

    [TestMethod] public void ConfidentValuesFillAndUnsureOnesAreFlagged()
    {
        var r = TranscriptAutoFill.ParseCloudJson(Reply("annual", "12", Mark("Toán", "8.5", 0.98) + "," + Mark("Vật lí", "\"7,0\"", 0.6) + "," + Mark("Hóa học", "null", 0.2)), 12, T);
        Assert.AreEqual(0, r.Warnings.Count);
        var toan = r.Fields.Single(f => f.Key == "12:mark-0"); Assert.AreEqual("8.5", toan.Value); Assert.IsFalse(toan.Uncertain);
        var ly = r.Fields.Single(f => f.Key == "12:mark-1"); Assert.AreEqual("7.0", ly.Value); Assert.IsTrue(ly.Uncertain); StringAssert.Contains(ly.Reason, "60");
        Assert.IsFalse(r.Fields.Any(f => f.Key == "12:mark-2"));
        Assert.AreEqual("Tốt", r.Fields.Single(f => f.Key == "12:academic").Value);
        Assert.AreEqual("THPT Mô Phỏng", r.Fields.Single(f => f.Key == "12:school").Value);
    }
    [TestMethod] public void OutOfRangeAndOddValuesAreNeverFilledSilently()
    {
        var r = TranscriptAutoFill.ParseCloudJson(Reply("annual", "11", Mark("Toán", "85", 0.99) + "," + Mark("Ngữ văn", "8.25", 0.99) + "," + Mark("Lịch sử", "\"tám\"", 0.99), ",\"conduct\":{\"value\":\"Xuất sắc\",\"confidence\":0.99}"), 11, T);
        Assert.IsFalse(r.Fields.Any(f => f.Key == "11:mark-0"));
        Assert.IsFalse(r.Fields.Any(f => f.Key == "11:mark-5"));
        Assert.IsFalse(r.Fields.Any(f => f.Key == "11:mark-4"));
        Assert.IsTrue(r.Fields.Single(f => f.Key == "11:conduct").Uncertain);
        Assert.AreEqual(3, r.Warnings.Count);
    }
    [TestMethod] public void WrongGradeOrSemesterPageRejectsEverything()
    {
        var wrong = TranscriptAutoFill.ParseCloudJson(Reply("annual", "10", Mark("Toán", "9", 0.99)), 12, T);
        Assert.AreEqual(10, wrong.DetectedGrade); Assert.AreEqual(0, wrong.Fields.Count); StringAssert.Contains(wrong.Warnings[0], "lớp 10");
        var semester = TranscriptAutoFill.ParseCloudJson(Reply("semester", "12", Mark("Toán", "9", 0.99)), 12, T);
        Assert.AreEqual(0, semester.Fields.Count); StringAssert.Contains(semester.Warnings[0], "học kỳ");
        var other = TranscriptAutoFill.ParseCloudJson(Reply("other", "null", Mark("Toán", "9", 0.99)), 12, T);
        Assert.AreEqual(0, other.Fields.Count);
        Assert.ThrowsException<InvalidOperationException>(() => TranscriptAutoFill.ParseCloudJson("không có JSON", 12, T));
    }
    [TestMethod] public void LocalOcrUsesAnnualColumnAndWordConfidence()
    {
        string tsv = File.ReadAllText("Bang_CaNam_gia_lap.tsv");
        var r = TranscriptAutoFill.FromLocalOcr(tsv, 12, T);
        Assert.IsTrue(r.Fields.Count > 0);
        Assert.IsTrue(r.Fields.All(f => f.Key.StartsWith("12:mark-")));
        var expected = GradeTableOcr.ExtractAnnualTable(tsv).Where(s => s.Key.StartsWith("full-")).ToList();
        Assert.AreEqual(expected.Count, r.Fields.Count);
        var low = TranscriptAutoFill.FromLocalOcr(tsv, 12, 0.999);
        Assert.IsTrue(low.Fields.All(f => f.Uncertain == (f.Confidence < 0.999)));
        Assert.AreEqual(0, TranscriptAutoFill.FromLocalOcr("", 12, T).Fields.Count);
    }

    private sealed class FakeServer(HttpStatusCode code, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Last; public string Sent = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Last = request; Sent = await request.Content!.ReadAsStringAsync(ct); return new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") }; }
    }
    private sealed class FakeFile(string name, byte[] data) : IBrowserFile
    {
        public string Name => name; public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch; public long Size => data.Length; public string ContentType => "image/png";
        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) => new MemoryStream(data);
    }
    private static TranscriptAutoFill Service(FakeServer server, string? key, bool enabled=true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ai:EnableCloudPractice"] = enabled.ToString(), ["Ai:AnthropicApiKey"] = key ?? "", ["Ai:Model"] = "test-model" }).Build();
        return new(config, new LocalOcrService(config), new HttpClient(server));
    }
    private static string Message(string escapedText, string stop = "end_turn")
        => "{\"id\":\"msg_1\",\"type\":\"message\",\"role\":\"assistant\",\"model\":\"test-model\",\"stop_reason\":\"" + stop + "\",\"stop_sequence\":null,\"usage\":{\"input_tokens\":1,\"output_tokens\":1},\"content\":[{\"type\":\"text\",\"text\":\"" + escapedText + "\"}]}";
    [TestMethod] public void SchemaListsFillOnlyWhatWasRead()
    {
        var r = TranscriptAutoFill.ParseCloudJson("""{"page_kind":"annual","grade":12,"fields":[{"name":"school","value":"THPT Mẫu","confidence":0.97},{"name":"conduct","value":"Tốt","confidence":0.5}],"marks":[{"name":"Tin học","value":9.5,"confidence":0.99}]}""", 12, T);
        Assert.AreEqual(12, r.DetectedGrade); CollectionAssert.AreEquivalent(new[] { "12:school", "12:conduct", "12:mark-8" }, r.Fields.Select(f => f.Key).ToArray());
        Assert.IsTrue(r.Fields.Single(f => f.Key == "12:conduct").Uncertain); Assert.AreEqual("9.5", r.Fields.Single(f => f.Key == "12:mark-8").Value);
    }
    /// <summary>AI lỗi thì Tesseract đọc thay và nêu lý do; máy không cài Tesseract thì báo lỗi của AI.</summary>
    [TestMethod] public async Task FailedOrUnfinishedAiFallsBackToTesseract()
    {
        var file = new FakeFile("hocba.png", File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Bang_KeO_gia_lap.png")));
        foreach (var server in new[] { new FakeServer(HttpStatusCode.BadRequest, "{\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"Your credit balance is too low\"}}"), new FakeServer(HttpStatusCode.OK, Message("{", "max_tokens")) })
        {
            var service = Service(server, "sk-test");
            if (!service.LocalAvailable) { await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.ReadAsync(file, 12, true, CancellationToken.None)); continue; }
            var r = await service.ReadAsync(file, 12, true, CancellationToken.None);
            Assert.AreEqual("Tesseract trên máy", r.Engine); Assert.AreEqual(10, r.Fields.Count); StringAssert.Contains(r.Warnings[0], "Tesseract đọc thay");
        }
    }
    [TestMethod] public async Task CloudRequestCarriesImageKeyAndModelAndParsesReply()
    {
        string reply = Reply("annual", "12", Mark("Toán", "8.5", 0.98)).Replace("\"", "\\\"").Replace("\n", "\\n");
        var server = new FakeServer(HttpStatusCode.OK, Message(reply));
        var service = Service(server, "sk-test"); Assert.IsTrue(service.CloudAvailable);
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3];
        var r = await service.ReadAsync(new FakeFile("hocba.png", png), 12, true, CancellationToken.None);
        Assert.AreEqual("AI Claude", r.Engine); Assert.AreEqual("8.5", r.Fields.Single(f => f.Key == "12:mark-0").Value);
        Assert.AreEqual("https://api.anthropic.com/v1/messages", server.Last!.RequestUri!.GetLeftPart(UriPartial.Path));
        Assert.IsTrue(server.Last.Headers.Any(h => h.Key.ToLowerInvariant() is "authorization" or "x-api-key" && h.Value.Single().EndsWith("sk-test"))); // SDK tự chọn header cho key
        Assert.IsFalse(server.Sent.Contains("temperature")); StringAssert.Contains(server.Sent, "json_schema");
        StringAssert.Contains(server.Sent, "\"model\":\"test-model\""); StringAssert.Contains(server.Sent, Convert.ToBase64String(png));
    }
    [TestMethod] public async Task CloudErrorsBecomePlainMessagesAndNoKeyMeansNoUpload()
    {
        var denied = Service(new FakeServer(HttpStatusCode.Unauthorized, "{}"), "sk-bad");
        var e = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => denied.ReadAsync(new FakeFile("a.jpg", [255, 216, 255, 1]), 12, true, CancellationToken.None));
        StringAssert.Contains(e.Message, "API key");
        var server = new FakeServer(HttpStatusCode.OK, "{}"); var none = Service(server, "sk-test",false);
        Assert.IsFalse(none.CloudAvailable);
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => none.ReadAsync(new FakeFile("a.jpg", [255,216,255,1]), 12, true, CancellationToken.None));
        Assert.IsNull(server.Last);
    }

    // ---- AI chạy trên máy (Ollama): ảnh chỉ đi tới localhost, không ra Internet
    private sealed class OllamaServer(string tags, Func<string, (HttpStatusCode, string)> chat) : HttpMessageHandler
    {
        public List<string> Paths = new(); public string Sent = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.GetLeftPart(UriPartial.Path));
            if (request.RequestUri.AbsolutePath == "/api/tags") return new(HttpStatusCode.OK) { Content = new StringContent(tags, Encoding.UTF8, "application/json") };
            Sent = await request.Content!.ReadAsStringAsync(ct);
            var (code, body) = chat(Sent);
            return new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
    private static TranscriptAutoFill LocalService(HttpMessageHandler server, string? model = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ai:LocalModel"] = model }).Build();
        return new(config, new LocalOcrService(config), new HttpClient(server));
    }
    private const string Tags = """{"models":[{"name":"qwen2.5vl:7b","model":"qwen2.5vl:7b"},{"name":"llava:latest","model":"llava:latest"}]}""";
    private static string Chat(string content, string reason = "stop") => "{\"model\":\"qwen2.5vl:7b\",\"message\":{\"role\":\"assistant\",\"content\":" + System.Text.Json.JsonSerializer.Serialize(content) + "},\"done\":true,\"done_reason\":\"" + reason + "\"}";

    [TestMethod] public async Task LocalAiReadsOnThisComputerWithSchemaAndNoUpload()
    {
        string json = """{"page_kind":"annual","grade":12,"fields":[{"name":"school","value":"THPT Mẫu","confidence":0.97}],"marks":[{"name":"Toán","value":8.5,"confidence":0.98},{"name":"Vật lí","value":7,"confidence":0.6}]}""";
        var server = new OllamaServer(Tags, _ => (HttpStatusCode.OK, Chat(json)));
        var service = LocalService(server);
        Assert.IsFalse(service.CloudAvailable); Assert.IsTrue(await service.CheckLocalAiAsync());
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3];
        var r = await service.ReadAsync(new FakeFile("hocba.png", png), 12, false, CancellationToken.None);
        Assert.AreEqual("AI trên máy (qwen2.5vl:7b)", r.Engine);
        Assert.AreEqual("8.5", r.Fields.Single(f => f.Key == "12:mark-0").Value); Assert.IsTrue(r.Fields.Single(f => f.Key == "12:mark-1").Uncertain);
        Assert.AreEqual("THPT Mẫu", r.Fields.Single(f => f.Key == "12:school").Value);
        Assert.IsTrue(server.Paths.All(u => u.StartsWith("http://localhost:11434/")));
        StringAssert.Contains(server.Sent, "\"format\":{"); StringAssert.Contains(server.Sent, "\"stream\":false"); StringAssert.Contains(server.Sent, Convert.ToBase64String(png));
        StringAssert.Contains(r.Warnings.Last(), "tự chấm độ tin cậy");
    }
    [TestMethod] public async Task LocalAiNeedsTheModelAndCanBeTurnedOff()
    {
        Assert.IsTrue(TranscriptAutoFill.HasModel(Tags, "llava")); Assert.IsTrue(TranscriptAutoFill.HasModel(Tags, "QWEN2.5VL:7B"));
        Assert.IsFalse(TranscriptAutoFill.HasModel(Tags, "qwen2.5vl")); Assert.IsFalse(TranscriptAutoFill.HasModel("{}", "llava"));
        Assert.IsFalse(await LocalService(new OllamaServer(Tags, _ => (HttpStatusCode.OK, "")), "gemma3:4b").CheckLocalAiAsync());
        var off = new OllamaServer(Tags, _ => (HttpStatusCode.OK, ""));
        Assert.IsFalse(await LocalService(off, "off").CheckLocalAiAsync()); Assert.AreEqual(0, off.Paths.Count);
    }
    [TestMethod] public async Task LocalAiErrorsBecomePlainMessages()
    {
        Assert.ThrowsException<InvalidOperationException>(() => TranscriptAutoFill.ParseOllamaReply(Chat("{\"page_kind\":", "length")));
        Assert.ThrowsException<InvalidOperationException>(() => TranscriptAutoFill.ParseOllamaReply("not json"));
        foreach (var (code, body, words) in new[] { (HttpStatusCode.NotFound, "{\"error\":\"model not found\"}", "ollama pull"), (HttpStatusCode.InternalServerError, "{\"error\":\"model requires more system memory (9 GiB) than is available\"}", "RAM") })
        {
            var service = LocalService(new OllamaServer(Tags, _ => (code, body)));
            // Máy có Tesseract thì Tesseract đọc thay và lỗi của AI đứng đầu phần cảnh báo; không có thì lỗi được báo thẳng.
            string message;
            try { message = (await service.ReadAsync(new FakeFile("a.png", [137, 80, 78, 71]), 12, false, CancellationToken.None)).Warnings[0]; }
            catch (InvalidOperationException e) { message = e.Message; }
            StringAssert.Contains(message, words);
        }
    }
    [TestMethod] public void PreviewOnlyAppliesSelectedValuesAndNeverOverwritesStaleInput()
    {
        var result=TranscriptAutoFill.ParseCloudJson(Reply("annual","12",Mark("Toán","8.5",0.95)),12,T);
        var row=new SchoolYear {School="Trường do người dùng nhập"};
        var before=result.Fields.ToDictionary(f=>f.Key,f=>TranscriptAutoFill.CurrentValue(row,12,f.Key));
        Assert.IsNull(row.Marks[0]);
        TranscriptAutoFill.ApplySelected(row,12,result,before,new[]{"12:mark-0"});
        Assert.AreEqual((decimal?)8.5m,row.Marks[0]);
        Assert.AreEqual("Trường do người dùng nhập",row.School);
        row.School="Đã chỉnh";
        Assert.ThrowsException<InvalidOperationException>(()=>TranscriptAutoFill.ApplySelected(row,12,result,before,new[]{"12:academic","12:school"}));
        Assert.AreEqual("",row.Academic);
        row.Period=SchoolYear.FirstSemester;
        Assert.ThrowsException<InvalidOperationException>(()=>TranscriptAutoFill.ApplySelected(row,12,result,before,new[]{"12:academic"}));
    }
    [TestMethod] public void MissingGradeOrAnnualMarkerReturnsNoSuggestions()
    {
        Assert.AreEqual(0,TranscriptAutoFill.ParseCloudJson(Reply("annual","null",""),12,T).Fields.Count);
        Assert.AreEqual(0,TranscriptAutoFill.ParseCloudJson(Reply("","12",""),12,T).Fields.Count);
    }
}
