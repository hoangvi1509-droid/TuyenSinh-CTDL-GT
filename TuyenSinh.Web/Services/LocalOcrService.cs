using System.Diagnostics;
using Microsoft.AspNetCore.Components.Forms;

namespace TuyenSinh.Web.Services;

/// <summary>OCR theo yêu cầu trên máy chạy Blazor; không gọi dịch vụ đám mây, không lưu chứng từ lâu dài.</summary>
public sealed record LocalOcrResult(string Text, string Tsv);

public sealed class LocalOcrService(IConfiguration config)
{
    public const long MaxBytes = 10 * 1024 * 1024;
    private readonly SemaphoreSlim gate = new(1,1);
    private const string Missing = "Chưa tìm thấy Tesseract trên máy. Cài Tesseract 5 vào thư mục mặc định (C:\\Program Files\\Tesseract-OCR) hoặc đặt biến môi trường Ocr__Tesseract, rồi thử lại. Xem Docs/OCR_V1_4.md.";
    /// <summary>False khi không tìm thấy tesseract; giao diện báo trước khi người dùng chọn ảnh. Kiểm tra lại mỗi lần gọi nên cài xong không cần khởi động lại.</summary>
    public bool Available => FindTesseract() is not null;
    /// <summary>Thứ tự: cấu hình Ocr:Tesseract, PATH, rồi các thư mục cài mặc định trên Windows (bộ cài không tự thêm PATH).</summary>
    private string? FindTesseract()
    {
        string exe = OperatingSystem.IsWindows() ? "tesseract.exe" : "tesseract";
        if (config["Ocr:Tesseract"] is { Length: > 0 } configured)
        {
            if (File.Exists(configured)) return configured;
            return Path.GetFileName(configured) == configured ? InPath(OperatingSystem.IsWindows() && !Path.HasExtension(configured) ? configured + ".exe" : configured) : null;
        }
        if (InPath(exe) is { } found) return found;
        if (!OperatingSystem.IsWindows()) return null;
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") })
        {
            string path = Path.Combine(root, "Tesseract-OCR", exe);
            if (File.Exists(path)) return path;
        }
        return null;
    }
    private static string? InPath(string exe)
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string path = Path.Combine(dir.Trim('"'), exe);
            if (File.Exists(path)) return path;
        }
        return null;
    }
    /// <summary>Gói ngôn ngữ vie+eng đi kèm dự án (tessdata/), vì bộ cài Windows mặc định không có tiếng Việt.</summary>
    private string TessData => config["Ocr:TessData"] is { Length: > 0 } d ? d : Path.Combine(AppContext.BaseDirectory, "tessdata");
    public async Task<LocalOcrResult> ReadAsync(IBrowserFile file, int page, CancellationToken cancellationToken)
    {
        return await ReadSourceAsync(file.Name,file.Size,ct=>file.OpenReadStream(MaxBytes,ct),page,cancellationToken);
    }
    public Task<LocalOcrResult> ReadStoredAsync(DocumentContent document,int page,CancellationToken cancellationToken)
        => ReadSourceAsync(document.Info.Name,document.Data.LongLength,_=>new MemoryStream(document.Data,writable:false),page,cancellationToken);
    private async Task<LocalOcrResult> ReadSourceAsync(string name,long size,Func<CancellationToken,Stream> open,int page,CancellationToken cancellationToken)
    {
        if (size <= 0 || size > MaxBytes) throw new InvalidOperationException("Tệp phải có kích thước từ 1 byte đến 10 MB.");
        if (page is < 1 or > 30) throw new InvalidOperationException("Chỉ hỗ trợ chọn trang PDF từ 1 đến 30.");
        string ext = Path.GetExtension(name).ToLowerInvariant();
        if (ext is not (".pdf" or ".png" or ".jpg" or ".jpeg" or ".webp")) throw new InvalidOperationException("Chỉ hỗ trợ PDF, JPG, PNG, WebP.");
        if (!await gate.WaitAsync(0, cancellationToken)) throw new InvalidOperationException("OCR đang bận. Thử lại sau khi lượt hiện tại hoàn tất.");
        string dir = Path.Combine(Path.GetTempPath(), "tuyensinh-ocr-" + Guid.NewGuid().ToString("N"));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        var ct = timeout.Token;
        try
        {
            Directory.CreateDirectory(dir);
            string input = Path.Combine(dir,"input"+ext);
            await using (var source = open(ct))
            await using (var dest = File.Create(input)) await source.CopyToAsync(dest, ct);
            if (!ValidHeader(input, ext)) throw new InvalidOperationException("Nội dung tệp không đúng định dạng đã chọn.");
            if (ext == ".pdf")
            {
                string prefix = Path.Combine(dir, "page");
                await Run(config["Ocr:PdfToPpm"] ?? "pdftoppm", ["-f",page.ToString(),"-l",page.ToString(),"-r","200","-scale-to","2400","-png","-singlefile",input,prefix],ct);
                input = prefix+".png";
                if (!File.Exists(input)) throw new InvalidOperationException("Không đọc được trang PDF đã chọn.");
            }
            string outputBase=Path.Combine(dir,"ocr");
            // psm 4 giữ được bảng có đường kẻ ô như học bạ thật; psm 6 đọc cả đường kẻ thành chữ. Dùng -c thay cho tệp cấu hình "txt tsv" vì tessdata đi kèm không có thư mục configs.
            await Run(FindTesseract() ?? throw new InvalidOperationException(Missing),[input,outputBase,"--tessdata-dir",TessData,"-l","vie+eng","--psm","4","-c","preserve_interword_spaces=1","-c","tessedit_create_txt=1","-c","tessedit_create_tsv=1"],ct);
            string output=await File.ReadAllTextAsync(outputBase+".txt",ct);
            string tsv=File.Exists(outputBase+".tsv") && new FileInfo(outputBase+".tsv").Length<=2_000_000 ? await File.ReadAllTextAsync(outputBase+".tsv",ct) : "";
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Không nhận dạng được chữ. Hãy dùng ảnh rõ và đúng chiều hoặc nhập thủ công.");
            return new(output.Length > 40000 ? output[..40000] : output,tsv);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { throw new InvalidOperationException("OCR quá thời gian 60 giây. Hãy thử trang nhỏ hơn."); }
        catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException("Không chạy được Tesseract, hoặc chưa cài Poppler (chỉ cần khi đọc PDF). Xem Docs/OCR_V1_4.md."); }
        finally { try { if (Directory.Exists(dir)) Directory.Delete(dir,true); } catch (IOException) { } catch (UnauthorizedAccessException) { } finally { gate.Release(); } }
    }
    private static bool ValidHeader(string path,string ext)
    {
        using var stream=File.OpenRead(path); Span<byte> b=stackalloc byte[12]; int n=stream.Read(b);
        return ext switch { ".pdf"=>n>=5&&b[..5].SequenceEqual("%PDF-"u8), ".png"=>n>=8&&b[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}), ".jpg" or ".jpeg"=>n>=3&&b[0]==255&&b[1]==216&&b[2]==255, ".webp"=>n>=12&&b[..4].SequenceEqual("RIFF"u8)&&b[8..12].SequenceEqual("WEBP"u8), _=>false };
    }
    private static async Task<string> Run(string executable,string[] args,CancellationToken ct)
    {
        var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8};
        foreach(var a in args) info.ArgumentList.Add(a);
        using var p=Process.Start(info)??throw new InvalidOperationException("Không khởi động được công cụ OCR.");
        try
        {
            var output=p.StandardOutput.ReadToEndAsync(ct); var error=p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct); await Task.WhenAll(output,error);
            if(p.ExitCode!=0) throw new InvalidOperationException("Công cụ OCR/PDF không xử lý được tệp. Kiểm tra định dạng và gói ngôn ngữ vie+eng.");
            return await output;
        }
        finally { if(!p.HasExited){try{p.Kill(true);await p.WaitForExitAsync();}catch(InvalidOperationException){}} }
    }
}
