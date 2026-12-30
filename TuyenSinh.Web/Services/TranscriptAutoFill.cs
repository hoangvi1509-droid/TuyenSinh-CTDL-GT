using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.AspNetCore.Components.Forms;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>One value read from a transcript image. Suggestions are never applied without individual confirmation.</summary>
public sealed record AutoFillField(string Key, string Label, string Value, double Confidence, bool Uncertain, string? Reason);
/// <summary>Result of reading one transcript page. <see cref="Engine"/> is shown to the person ("AI Claude", "AI trên máy (…)" or "Tesseract trên máy").</summary>
public sealed record AutoFillResult(string Engine, int? DetectedGrade, List<AutoFillField> Fields, List<string> Warnings);

/// <summary>Reads one page of a school transcript (học bạ) image and proposes values for one grade row of the form.
/// Three engines, tried in this order: Claude vision (only when an API key is configured AND the person agreed to send
/// the image), a vision model run on this computer by Ollama (the image never leaves the machine), then the local
/// Tesseract OCR already used by the app. Every value passes the same checks; anything doubtful is marked uncertain.
/// Nothing is saved: values go into the draft form, and the person still has to review and submit with OTP.</summary>
public sealed class TranscriptAutoFill
{
    public const long MaxCloudBytes = 5 * 1024 * 1024;
    public static readonly string[] Ratings = ["Tốt", "Khá", "Đạt", "Chưa đạt", "Giỏi", "Trung bình", "Yếu", "Kém"];
    private static readonly string[] TextKeys = ["school", "region", "province", "schoolCode", "academic", "conduct"];
    private static readonly string[] JsonNames = ["school", "region", "province_code", "school_code", "academic", "conduct"];
    private static readonly string[] TextLabels = ["Trường", "Khu vực", "Mã tỉnh", "Mã trường", "Học tập", "Rèn luyện"];
    private readonly IConfiguration config;
    private readonly LocalOcrService ocr;
    private readonly HttpClient http, localHttp;
    private readonly SemaphoreSlim gate = new(2, 2);

    public TranscriptAutoFill(IConfiguration config, LocalOcrService ocr, HttpClient http, HttpClient? localHttp = null)
    { this.config = config; this.ocr = ocr; this.http = http; this.localHttp = localHttp ?? http; }

    private string? ApiKey => config["Ai:AnthropicApiKey"] is { Length: > 0 } k ? k : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    private string Model => config["Ai:Model"] ?? "";
    /// <summary>Fixed to the official host; tests inject an HTTP message handler.</summary>
    private const string BaseUrl = "https://api.anthropic.com";
    /// <summary>Values the engine is less sure of than this (0–1) are marked uncertain.</summary>
    public double Threshold => double.TryParse(config["Ai:ConfidenceThreshold"], NumberStyles.Float, CultureInfo.InvariantCulture, out var t) && t is > 0 and < 1 ? t : 0.85;
    public bool LocalAvailable => ocr.Available;
    /// <summary>Off unless the server owner turns it on and names both a key and a model.</summary>
    public bool CloudAvailable => config.GetValue<bool>("Ai:EnableCloudPractice") && !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Model);
    /// <summary>Vision model served by Ollama on this computer. "off" turns the local AI off.</summary>
    public string LocalModel => config["Ai:LocalModel"] is { Length: > 0 } m ? m.Trim() : "qwen2.5vl:7b";
    private string OllamaUrl => (config["Ai:OllamaUrl"] is { Length: > 0 } u ? u : "http://localhost:11434").TrimEnd('/');
    // "On this computer" must stay true: any address that is not loopback turns the local AI off.
    private bool LocalAiOff => string.Equals(LocalModel, "off", StringComparison.OrdinalIgnoreCase) || !Uri.TryCreate(OllamaUrl, UriKind.Absolute, out var u) || !u.IsLoopback;
    public string LocalEngine => $"AI trên máy ({LocalModel})";
    public const long MaxLocalBytes = 10 * 1024 * 1024;
    public static string Key(int grade, string field) => $"{grade}:{field}";

    public async Task<AutoFillResult> ReadAsync(IBrowserFile file, int grade, bool useCloud, CancellationToken ct)
    {
        if (grade is < 10 or > 12) throw new ArgumentException("Chọn lớp 10, 11 hoặc 12.");
        string ext = Path.GetExtension(file.Name).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp")) throw new InvalidOperationException("Chỉ nhận ảnh JPG, PNG hoặc WebP.");
        if (!await gate.WaitAsync(0, ct)) throw new InvalidOperationException("Máy đang đọc ảnh khác. Thử lại sau vài giây.");
        try
        {
            if (useCloud)
            {
                if (!CloudAvailable) throw new InvalidOperationException("Chế độ AI thử nghiệm chưa được bật.");
                if (file.Size is < 1 or > MaxCloudBytes) throw new InvalidOperationException("Ảnh lớn hơn 5 MB. Hãy chụp lại nhỏ hơn hoặc bỏ đánh dấu ô đồng ý để đọc trên máy.");
                try
                {
                    using var buffer = new MemoryStream();
                    await using (var s = file.OpenReadStream(MaxCloudBytes, ct)) await s.CopyToAsync(buffer, ct);
                    byte[] image = buffer.ToArray();
                    if (!MatchesImage(image, ext)) throw new InvalidOperationException("Nội dung ảnh không khớp định dạng tệp.");
                    return ParseCloudJson(await AskClaudeAsync(image, ext, ct), grade, Threshold);
                }
                catch (InvalidOperationException ai) when (ocr.Available)
                {
                    // AI không dùng được thì vẫn đọc bằng Tesseract, và nói rõ lý do. Tesseract cũng lỗi thì báo lỗi gốc của AI.
                    AutoFillResult backup;
                    try { backup = FromLocalOcr((await ocr.ReadAsync(file, 1, ct)).Tsv, grade, Threshold); }
                    catch (InvalidOperationException) { throw ai; }
                    backup.Warnings.Insert(0, ai.Message + " Kết quả dưới đây do Tesseract đọc thay.");
                    return backup;
                }
            }
            if (await CheckLocalAiAsync(ct))
            {
                if (file.Size > MaxLocalBytes) throw new InvalidOperationException("Ảnh lớn hơn 10 MB. Hãy chụp lại nhỏ hơn.");
                try
                {
                    using var buffer = new MemoryStream();
                    await using (var s = file.OpenReadStream(MaxLocalBytes, ct)) await s.CopyToAsync(buffer, ct);
                    var read = ParseCloudJson(await AskOllamaAsync(buffer.ToArray(), ct), grade, Threshold, LocalEngine);
                    if (read.Fields.Count > 0) read.Warnings.Add("AI trên máy tự chấm độ tin cậy nên có thể chưa chính xác. Hãy so từng ô với ảnh, kể cả ô không tô đỏ.");
                    return read;
                }
                catch (InvalidOperationException ai) when (ocr.Available)
                {
                    AutoFillResult backup;
                    try { backup = FromLocalOcr((await ocr.ReadAsync(file, 1, ct)).Tsv, grade, Threshold); }
                    catch (InvalidOperationException) { throw ai; }
                    backup.Warnings.Insert(0, ai.Message + " Kết quả dưới đây do Tesseract đọc thay.");
                    return backup;
                }
            }
            var local = await ocr.ReadAsync(file, 1, ct);
            return FromLocalOcr(local.Tsv, grade, Threshold);
        }
        finally { gate.Release(); }
    }

    private static bool MatchesImage(byte[] b,string ext) => ext switch
    {
        ".png" => b.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}),
        ".webp" => b.Length>=12 && b.AsSpan(0,4).SequenceEqual("RIFF"u8) && b.AsSpan(8,4).SequenceEqual("WEBP"u8),
        _ => b.AsSpan().StartsWith(new byte[]{255,216,255})
    };

    // ---------- Cloud engine (Claude vision, official Anthropic SDK)
    private const string Instructions = """
        Đây là ảnh một trang học bạ THPT Việt Nam. Hãy đọc các giá trị trong ảnh để điền vào phiếu.
        - Chỉ ghi những gì nhìn thấy trong ảnh. Giá trị nào không có hoặc không đọc được thì bỏ hẳn mục đó khỏi danh sách, không đoán.
        - Điểm môn: chỉ lấy cột "Cả năm" (CN), vì phiếu chỉ nhận điểm cả năm. Không dùng điểm HK I, HK II hay điểm thi lại thay thế.
        - Điểm nằm trong khoảng 0 đến 10. Dấu phẩy trong học bạ là dấu thập phân (8,5 là 8.5).
        - "academic" là kết quả học tập, "conduct" là kết quả rèn luyện. Giữ nguyên dấu tiếng Việt.
        - "confidence" từ 0 đến 1 cho từng giá trị: từ 0.95 khi chữ in rõ; dưới 0.8 khi viết tay khó đọc, mờ, bị che, bị con dấu đè hoặc có thể nhầm (1 với 7, 3 với 8, 5 với 6). Ô dưới 0.85 sẽ được tô đỏ để người dùng kiểm tra.
        - "page_kind": "annual" nếu có điểm cả năm, "semester" nếu chỉ có điểm học kỳ, "other" nếu không phải học bạ.
        - "grade": lớp ghi trên trang; ghi 0 nếu không thấy.
        """;

    /// <summary>Lists instead of nullable properties: the model leaves out what it cannot read.</summary>
    private static Dictionary<string, JsonElement> Schema()
    {
        static object Items(string[] names, string valueType) => new
        {
            type = "array",
            items = new
            {
                type = "object",
                properties = new { name = new { type = "string", @enum = names }, value = new { type = valueType }, confidence = new { type = "number" } },
                required = new[] { "name", "value", "confidence" }, additionalProperties = false
            }
        };
        return new()
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(new
            {
                page_kind = new { type = "string", @enum = new[] { "annual", "semester", "other" } },
                grade = new { type = "integer", @enum = new[] { 0, 10, 11, 12 } },
                fields = Items(JsonNames, "string"),
                marks = Items(Exam2026.Subjects, "number")
            }),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "page_kind", "grade", "fields", "marks" }),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false)
        };
    }

    private async Task<string> AskClaudeAsync(byte[] image, string ext, CancellationToken ct)
    {
        var media = ext switch { ".png" => MediaType.ImagePng, ".webp" => MediaType.ImageWebP, _ => MediaType.ImageJpeg };
        var client = new AnthropicClient { ApiKey = ApiKey, BaseUrl = BaseUrl, HttpClient = http, Timeout = TimeSpan.FromSeconds(60), MaxRetries = 1 };
        try
        {
            var reply = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = Model, MaxTokens = 16000,
                // A safety refusal is re-served by the recommended fallback model inside the same call.
                Betas = ["server-side-fallback-2026-07-01"], Fallbacks = new Default(),
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium, Format = new BetaJsonOutputFormat { Schema = Schema() } },
                Messages = [new BetaUserMessageParam { Content = new List<BetaContentBlockParam>
                {
                    new BetaImageBlockParam { Source = new BetaBase64ImageSource { Data = Convert.ToBase64String(image), MediaType = media } },
                    new BetaTextBlockParam { Text = Instructions }
                } }]
            }, ct);
            if (reply.StopReason != "end_turn") throw new InvalidOperationException("AI không đọc xong ảnh này.");
            return reply.Content.Select(b => b.Value).OfType<BetaTextBlock>().LastOrDefault()?.Text ?? throw new InvalidOperationException("AI không trả về nội dung.");
        }
        catch (AnthropicUnauthorizedException) { throw new InvalidOperationException("API key của dịch vụ AI không hợp lệ. Kiểm tra biến ANTHROPIC_API_KEY."); }
        catch (AnthropicForbiddenException) { throw new InvalidOperationException("API key không có quyền dùng dịch vụ AI này."); }
        catch (AnthropicRateLimitException) { throw new InvalidOperationException("Dịch vụ AI đang giới hạn số lượt. Đợi một lát rồi thử lại."); }
        catch (AnthropicApiException e) { throw new InvalidOperationException($"Dịch vụ AI báo lỗi ({(int)e.StatusCode}){(e.Message.Contains("credit balance", StringComparison.OrdinalIgnoreCase) ? ": tài khoản đã hết tiền" : "")}."); }
        catch (AnthropicIOException) { throw new InvalidOperationException("Không kết nối được dịch vụ AI. Kiểm tra mạng."); }
        catch (AnthropicException) { throw new InvalidOperationException("Không đọc được phản hồi của dịch vụ AI."); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InvalidOperationException("Dịch vụ AI phản hồi quá lâu."); }
    }

    // ---------- Local AI engine (vision model served by Ollama on this computer; nothing is sent over the internet)
    private (DateTime At, bool Ready) localProbe = (DateTime.MinValue, false);

    /// <summary>True when Ollama answers on <c>Ai:OllamaUrl</c> and already has <see cref="LocalModel"/>. Cached for 30 s.</summary>
    public async Task<bool> CheckLocalAiAsync(CancellationToken ct = default)
    {
        if (LocalAiOff) return false;
        var last = localProbe;
        if (DateTime.UtcNow - last.At < TimeSpan.FromSeconds(30)) return last.Ready;
        bool ready = false;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(TimeSpan.FromSeconds(2));
            using var res = await localHttp.GetAsync(OllamaUrl + "/api/tags", cts.Token);
            if (res.IsSuccessStatusCode) ready = HasModel(await res.Content.ReadAsStringAsync(cts.Token), LocalModel);
        }
        catch (Exception e) when ((e is HttpRequestException or OperationCanceledException or JsonException) && !ct.IsCancellationRequested) { }
        localProbe = (DateTime.UtcNow, ready);
        return ready;
    }

    /// <summary>Is the model in Ollama's /api/tags list? "qwen2.5vl" matches "qwen2.5vl:latest"; a tag must match exactly.</summary>
    public static bool HasModel(string tagsJson, string model)
    {
        using var doc = JsonDocument.Parse(tagsJson);
        if (!doc.RootElement.TryGetProperty("models", out var list) || list.ValueKind != JsonValueKind.Array) return false;
        string want = model.Contains(':') ? model : model + ":latest";
        foreach (var m in list.EnumerateArray())
            foreach (var p in new[] { "name", "model" })
                if (m.TryGetProperty(p, out var n) && n.ValueKind == JsonValueKind.String && string.Equals(n.GetString(), want, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private async Task<string> AskOllamaAsync(byte[] image, CancellationToken ct)
    {
        var body = new Dictionary<string, object>
        {
            ["model"] = LocalModel, ["stream"] = false, ["keep_alive"] = "10m",
            ["format"] = Schema(),                       // Ollama keeps the answer inside this JSON schema
            ["options"] = new { temperature = 0 },
            ["messages"] = new[] { new { role = "user", content = Instructions, images = new[] { Convert.ToBase64String(image) } } }
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, OllamaUrl + "/api/chat") { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
        try
        {
            using var res = await localHttp.SendAsync(req, ct);
            string text = await res.Content.ReadAsStringAsync(ct);
            if (res.StatusCode == HttpStatusCode.NotFound)
            {
                localProbe = (DateTime.MinValue, false);
                throw new InvalidOperationException($"Máy chưa có mô hình {LocalModel}. Mở cửa sổ lệnh và chạy: ollama pull {LocalModel}");
            }
            if (!res.IsSuccessStatusCode) throw new InvalidOperationException($"AI trên máy báo lỗi ({(int)res.StatusCode}){OllamaError(text)}");
            return ParseOllamaReply(text);
        }
        catch (HttpRequestException)
        {
            localProbe = (DateTime.MinValue, false);
            throw new InvalidOperationException($"Không kết nối được Ollama ở {OllamaUrl}. Mở ứng dụng Ollama rồi thử lại.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InvalidOperationException("AI trên máy đọc quá lâu nên đã dừng. Thử ảnh nhỏ hơn hoặc nhập tay."); }
    }
    private static string OllamaError(string body)
    {
        try
        {
            using var d = JsonDocument.Parse(body);
            if (d.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
            {
                string m = e.GetString()!;
                if (m.Contains("memory", StringComparison.OrdinalIgnoreCase)) return ": máy không đủ RAM cho mô hình này. Thử mô hình nhỏ hơn.";
                return ": " + (m.Length > 160 ? m[..160] + "…" : m) + ".";
            }
        }
        catch (JsonException) { }
        return ".";
    }
    /// <summary>Takes the assistant text out of an Ollama /api/chat reply (stream off). Public for tests.</summary>
    public static string ParseOllamaReply(string json)
    {
        try
        {
            using var d = JsonDocument.Parse(json);
            var root = d.RootElement;
            if (root.TryGetProperty("done_reason", out var r) && r.ValueKind == JsonValueKind.String && r.GetString() == "length")
                throw new InvalidOperationException("AI trên máy không đọc xong ảnh này.");
            if (root.TryGetProperty("message", out var m) && m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String && c.GetString() is { Length: > 0 } text)
                return text;
        }
        catch (JsonException) { }
        throw new InvalidOperationException("AI trên máy không trả về nội dung đọc được.");
    }

    /// <summary>Turns the model's JSON into checked fields. Public for tests; never trusts the model's numbers blindly.</summary>
    public static AutoFillResult ParseCloudJson(string reply, int grade, double threshold, string engine = "AI Claude")
    {
        int start = reply.IndexOf('{'), end = reply.LastIndexOf('}');
        if (start < 0 || end <= start) throw new InvalidOperationException("AI trả về nội dung không đọc được. Thử lại hoặc nhập tay.");
        JsonDocument doc;
        try { doc = JsonDocument.Parse(reply[start..(end + 1)]); }
        catch (JsonException) { throw new InvalidOperationException("AI trả về nội dung không đọc được. Thử lại hoặc nhập tay."); }
        using (doc)
        {
            var root = doc.RootElement; var fields = new List<AutoFillField>(); var warnings = new List<string>();
            string kind = root.TryGetProperty("page_kind", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString()! : "";
            int? detected = root.TryGetProperty("grade", out var g) && g.ValueKind == JsonValueKind.Number && g.TryGetInt32(out int gi) && gi is >= 10 and <= 12 ? gi : null;
            if (kind != "annual") { warnings.Add("Không xác nhận được bảng điểm cả năm; ảnh học kỳ hoặc ảnh khác bị bỏ qua."); return new(engine, detected, fields, warnings); }
            if (detected != grade) { warnings.Add($"Không xác nhận đúng lớp {grade} (AI đọc: {(detected is int d ? "lớp "+d : "chưa rõ")}). Không áp dụng."); return new(engine, detected, fields, warnings); }
            var texts = root.TryGetProperty("fields", out var list) && list.ValueKind == JsonValueKind.Array ? list : root;
            for (int i = 0; i < JsonNames.Length; i++)
            {
                if (!Read(texts, JsonNames[i], false, out var value, out double conf) || value is not string s || s.Trim().Length == 0) continue;
                s = s.Trim(); string? reason = null;
                if (s.Length > 100 || s.Any(char.IsControl)) continue;
                if (TextKeys[i] is "academic" or "conduct" && !Ratings.Contains(s, StringComparer.OrdinalIgnoreCase)) reason = "Không phải mức xếp loại thường gặp.";
                else if (TextKeys[i] is "academic" or "conduct") s = Ratings.First(r => string.Equals(r, s, StringComparison.OrdinalIgnoreCase));
                Add(fields, Key(grade, TextKeys[i]), TextLabels[i], s, conf, threshold, reason);
            }
            if (root.TryGetProperty("marks", out var marks) && marks.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                for (int i = 0; i < Exam2026.Subjects.Length; i++)
                {
                    if (!Read(marks, Exam2026.Subjects[i], true, out var value, out double conf) || value is null) continue;
                    if (value is not decimal m) { warnings.Add($"{Exam2026.Subjects[i]}: AI đọc ra giá trị không phải số, đã bỏ qua."); continue; }
                    string? reason = null;
                    if (m < 0 || m > 10) { warnings.Add($"{Exam2026.Subjects[i]}: AI đọc ra {m}, ngoài thang 0–10, đã bỏ qua."); continue; }
                    if (decimal.Round(m, 1) != m) { warnings.Add($"{Exam2026.Subjects[i]}: điểm nhiều hơn một chữ số thập phân, đã bỏ qua."); continue; }
                    Add(fields, Key(grade, $"mark-{i}"), Exam2026.Subjects[i], m.ToString(CultureInfo.InvariantCulture), conf, threshold, reason);
                }
            return new(engine, detected, fields, warnings);
        }
    }
    private static bool Read(JsonElement parent, string name, bool numeric, out object? value, out double confidence)
    {
        value = null; confidence = 0;
        JsonElement item = default;
        if (parent.ValueKind == JsonValueKind.Array)
        {
            // [{"name":"Toán","value":8.5,"confidence":0.98}, ...]
            foreach (var e in parent.EnumerateArray())
                if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String && n.GetString() == name) { item = e; break; }
        }
        else parent.TryGetProperty(name, out item);
        if (item.ValueKind != JsonValueKind.Object) return false;
        if (item.TryGetProperty("confidence", out var c) && c.ValueKind == JsonValueKind.Number) { if(c.TryGetDouble(out double raw) && double.IsFinite(raw) && raw is >= 0 and <= 1) confidence=raw; }
        if (!item.TryGetProperty("value", out var v)) return false;
        if (numeric)
            value = v.ValueKind switch
            {
                JsonValueKind.Number => v.TryGetDecimal(out var number) ? number : null,
                JsonValueKind.String => decimal.TryParse(v.GetString()?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) ? n : v.GetString(),
                _ => null
            };
        else
            value = v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Number => v.GetRawText(), _ => null };
        return true;
    }
    private static void Add(List<AutoFillField> fields, string key, string label, string value, double conf, double threshold, string? reason)
    {
        bool unsure = conf < threshold || reason is not null;
        fields.Add(new(key, label, value, conf, unsure, reason ?? (conf < threshold ? $"Độ tin cậy {Math.Round(conf*100)}%, dưới mức {Math.Round(threshold*100)}%." : null)));
    }

    // ---------- Local engine (Tesseract TSV, word-level confidence)
    /// <summary>Uses the app's coordinate parser for the annual column, then takes each value's own OCR confidence.</summary>
    public static AutoFillResult FromLocalOcr(string tsv, int grade, double threshold)
    {
        var fields = new List<AutoFillField>(); var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(tsv)) { warnings.Add("Không đọc được vị trí chữ trong ảnh. Hãy dùng ảnh rõ, chụp thẳng."); return new("Tesseract trên máy", null, fields, warnings); }
        foreach (var cell in GradeTableOcr.AnnualCells(tsv))
        {
            if(cell.Subject<0 || cell.Subject>=Exam2026.Subjects.Length) continue;
            Add(fields, Key(grade, $"mark-{cell.Subject}"), Exam2026.Subjects[cell.Subject],
                cell.Mark.ToString(CultureInfo.InvariantCulture), (double)(cell.Confidence/100m), threshold, null);
        }
        if (fields.Count == 0) warnings.Add("Không nhận ra bảng điểm cả năm (cần thấy tiêu đề HK I, HK II, Cả năm). Thử ảnh rõ hơn hoặc nhập tay.");
        else if (fields.Count < Exam2026.Subjects.Length) warnings.Add($"Chỉ đọc được {fields.Count}/{Exam2026.Subjects.Length} môn. Hãy nhập tay: {string.Join(", ", Exam2026.Subjects.Where((_, i) => fields.All(f => f.Key != Key(grade, $"mark-{i}"))))}.");
        warnings.Add("Chế độ đọc trên máy chỉ điền điểm các môn; tên trường và xếp loại hãy nhập tay.");
        return new("Tesseract trên máy", null, fields, warnings);
    }

    public static string CurrentValue(SchoolYear row, int grade, string key)
    {
        if(!key.StartsWith($"{grade}:",StringComparison.Ordinal)) throw new ArgumentException("Sai lớp.");
        string field=key[(key.IndexOf(':')+1)..];
        if(field.StartsWith("mark-") && int.TryParse(field.AsSpan(5),out int i) && i>=0 && i<row.Marks.Length)
            return row.Marks[i]?.ToString(CultureInfo.InvariantCulture) ?? "";
        return field switch { "school"=>row.School,"region"=>row.Region,"province"=>row.ProvinceCode,
            "schoolCode"=>row.SchoolCode,"academic"=>row.Academic,"conduct"=>row.Conduct,_=>throw new ArgumentException("Trường không hỗ trợ.") };
    }

    public static void ApplySelected(SchoolYear row,int grade, AutoFillResult result,
        IReadOnlyDictionary<string,string> before,IReadOnlyCollection<string> selected)
    {
        if(row.Period!=SchoolYear.FullYear || result.DetectedGrade!=grade || selected.Count==0)
            throw new InvalidOperationException("Chỉ áp dụng cho đúng lớp và bảng điểm cả năm.");
        var plan=new List<AutoFillField>();
        foreach(string key in selected)
        {
            var field=result.Fields.SingleOrDefault(f=>f.Key==key);
            if(field is null || !before.TryGetValue(key,out var original) || original!=CurrentValue(row,grade,key))
                throw new InvalidOperationException("Dữ liệu đã thay đổi hoặc gợi ý không hợp lệ. Hãy đọc lại.");
            if(key.Contains(":mark-") && (!decimal.TryParse(field.Value, NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var mark) || mark is <0 or >10 || decimal.Round(mark,1)!=mark))
                throw new InvalidOperationException("Điểm đọc không hợp lệ.");
            if(field.Value.Length>100 || field.Value.Any(char.IsControl))
                throw new InvalidOperationException("Nội dung không hợp lệ.");
            plan.Add(field);
        }
        foreach(var field in plan)
        {
            string key=field.Key[(field.Key.IndexOf(':')+1)..];
            string v=field.Value;
            if(key.StartsWith("mark-")) row.Marks[int.Parse(key.AsSpan(5),CultureInfo.InvariantCulture)]=decimal.Parse(v,CultureInfo.InvariantCulture);
            else switch(key)
            {
                case "school": row.School=v; break;
                case "region": row.Region=v; break;
                case "province": row.ProvinceCode=v; break;
                case "schoolCode": row.SchoolCode=v; break;
                case "academic": row.Academic=v; break;
                case "conduct": row.Conduct=v; break;
            }
        }
    }
}
