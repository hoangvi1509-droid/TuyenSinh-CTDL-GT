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
    private static readonly object traceLock=new();
    // Opt-in, bounded, local trace. Only constant stages or process exit codes; never names, paths, OCR text, or form data.
    public void Trace(string stage)
    {
        if(!bool.TryParse(config["Ocr:Diagnostics"],out bool enabled) || !enabled)return;
        try
        {
            lock(traceLock)
            {
                var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TuyenSinhBTL");
                Directory.CreateDirectory(folder);
                var path=Path.Combine(folder,"ocr-trace.log");
                if(File.Exists(path) && new FileInfo(path).Length>=64*1024)File.WriteAllText(path,"");
                File.AppendAllText(path,DateTimeOffset.UtcNow.ToString("O")+" "+stage+Environment.NewLine);
            }
        }
        catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
    }
    public async Task<LocalOcrResult> ReadAsync(IBrowserFile file, int page, CancellationToken cancellationToken)
    {
        return await ReadSourceAsync(file.Name,file.Size,ct=>file.OpenReadStream(MaxBytes,ct),page,cancellationToken);
    }
    public Task<LocalOcrResult> ReadStoredAsync(DocumentContent document,int page,CancellationToken cancellationToken)
        => ReadSourceAsync(document.Info.Name,document.Data.LongLength,_=>new MemoryStream(document.Data,writable:false),page,cancellationToken);
    public Task<ScanPreview> PreviewAsync(IBrowserFile file,CancellationToken cancellationToken)
        =>PreviewStreamAsync(file.Name,file.Size,ct=>file.OpenReadStream(MaxBytes,ct),cancellationToken);
    public Task<ScanPreview> PreviewStreamAsync(string name,long size,Func<CancellationToken,Stream> open,CancellationToken cancellationToken)
        =>WithSourceAsync<ScanPreview>(name,size,open,1,cancellationToken,
            async (input,dir,ext,ct)=>
            {
                int? pages=1;
                if(ext==".pdf")
                {
                    pages=null;
                    try
                    {
                        string meta=await Run(config["Ocr:PdfInfo"]??"pdfinfo",[input],ct);
                        foreach(string line in meta.Split('\n'))
                            if(line.StartsWith("Pages:",StringComparison.OrdinalIgnoreCase) &&
                               int.TryParse(line[6..].Trim(),out var count) && count>0)pages=count;
                    }
                    catch(Exception error) when(error is System.ComponentModel.Win32Exception or InvalidOperationException)
                    { /* A missing pdfinfo should not disable the first-page preview. */ }
                }
                var results=new List<string>();
                for(int i=1;i<=Math.Min(pages??1,4);i++)
                {
                    string pageFile=input;
                    if(ext==".pdf")
                    {
                        string n=i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        string target=Path.Combine(dir,"preview"+n);
                        await Run(config["Ocr:PdfToPpm"]??"pdftoppm",["-f",n,"-l",n,"-scale-to","1650","-singlefile","-png",input,target],ct);
                        pageFile=target+".png";
                    }
                    string text=await Run(FindTesseract()??throw new InvalidOperationException(Missing),[pageFile,"stdout","--tessdata-dir",TessData,"-l","vie+eng","--psm","6"],ct);
                    results.Add(text.Length<=40000?text:text[..40000]);
                }
                return new(pages,results.ToArray());
            });

    private Task<LocalOcrResult> ReadSourceAsync(string name,long size,Func<CancellationToken,Stream> open,int page,CancellationToken cancellationToken)
        =>WithSourceAsync<LocalOcrResult>(name,size,open,page,cancellationToken,async (input,dir,ext,ct)=>
        {
            if (ext == ".pdf")
            {
                string prefix = Path.Combine(dir, "page");
                await Run(config["Ocr:PdfToPpm"] ?? "pdftoppm", ["-f",page.ToString(),"-l",page.ToString(),"-r","200","-scale-to","2400","-png","-singlefile",input,prefix],ct);
                input = prefix+".png";
                if (!File.Exists(input)) throw new InvalidOperationException("Không đọc được trang PDF đã chọn.");
            }
            string outputBase=Path.Combine(dir,"ocr");
            await Run(FindTesseract() ?? throw new InvalidOperationException(Missing),[input,outputBase,"--tessdata-dir",TessData,"-l","vie+eng","--psm","4","-c","preserve_interword_spaces=1","-c","tessedit_create_txt=1","-c","tessedit_create_tsv=1"],ct);
            if(!File.Exists(outputBase+".txt") || !File.Exists(outputBase+".tsv"))
            {
                Trace("ocr-output-incomplete");
                throw new InvalidOperationException("OCR chưa tạo đủ dữ liệu chữ và tọa độ. Kiểm tra phiên bản Tesseract và gói ngôn ngữ eng/vie.");
            }
            if(new FileInfo(outputBase+".txt").Length>1_000_000)
                throw new InvalidOperationException("Quá nhiều văn bản. Hãy cắt riêng bảng điểm hoặc nhập tay.");
            string output=await File.ReadAllTextAsync(outputBase+".txt",ct);
            string tsv=File.Exists(outputBase+".tsv") && new FileInfo(outputBase+".tsv").Length<=2_000_000 ? await File.ReadAllTextAsync(outputBase+".tsv",ct) : "";
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Không nhận dạng được chữ. Hãy dùng ảnh rõ và đúng chiều hoặc nhập thủ công.");
            return new(output.Length > 40000 ? output[..40000] : output,tsv);
        });

    private async Task<T> WithSourceAsync<T>(string name,long size,Func<CancellationToken,Stream> open,int page,CancellationToken cancellationToken,
        Func<string,string,string,CancellationToken,Task<T>> process)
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
            Trace("transfer-start");
            Directory.CreateDirectory(dir);
            string input = Path.Combine(dir,"input"+ext);
            await using (var source = open(ct))
            await using (var dest = File.Create(input)) await source.CopyToAsync(dest, ct);
            Trace("transfer-complete");
            if (!ValidHeader(input, ext)) throw new InvalidOperationException("Nội dung tệp không đúng định dạng đã chọn.");
            OcrRasterGuard.Check(input,ext);
            Trace("file-preflight-ok");
            var result=await process(input,dir,ext,ct);
            Trace("operation-complete");
            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { Trace("timeout"); throw new InvalidOperationException("OCR quá thời gian 60 giây. Hãy thử trang nhỏ hơn."); }
        catch (System.ComponentModel.Win32Exception) { Trace("tool-start-failed"); throw new InvalidOperationException("Chưa cài Tesseract/Poppler hoặc chưa cấu hình đường dẫn. Xem Docs/OCR_V1_4.md."); }
        finally { try { if (Directory.Exists(dir)) Directory.Delete(dir,true); } catch (IOException) { } catch (UnauthorizedAccessException) { } finally { gate.Release(); } }
    }
    public Task<int?> StoredPageCount(DocumentContent file,CancellationToken ct)
    {
        if(file.Info.Mime!="application/pdf")return Task.FromResult<int?>(1);
        return WithSourceAsync<int?>(file.Info.Name,file.Data.LongLength,_=>new MemoryStream(file.Data,false),1,ct,async(input,dir,ext,token)=>
        {
            var data=await Run(config["Ocr:PdfInfo"]??"pdfinfo",[input],token);
            foreach(string line in data.Split('\n'))
                if(line.StartsWith("Pages:",StringComparison.OrdinalIgnoreCase) && int.TryParse(line[6..].Trim(),out int pages) && pages>0)return pages;
            return null;
        });
    }
    public Task<byte[]> PageImage(DocumentContent file,int page,CancellationToken ct)
    {
        if(file.Info.Mime!="application/pdf" && page==1)return Task.FromResult(file.Data);
        return RenderPage(file.Info.Name,file.Data.LongLength,_=>new MemoryStream(file.Data,false),page,ct);
    }
    public Task<byte[]> LocalPageImage(IBrowserFile file,int page,CancellationToken ct)
        =>RenderPage(file.Name,file.Size,c=>file.OpenReadStream(MaxBytes,c),page,ct);

    private Task<byte[]> RenderPage(string name,long size,Func<CancellationToken,Stream> open,int page,CancellationToken ct)
    {
        return WithSourceAsync<byte[]>(name,size,open,page,ct,async(input,dir,ext,token)=>
        {
            if(ext!=".pdf")
            {
                if(page!=1)throw new InvalidOperationException();
                return await File.ReadAllBytesAsync(input,token);
            }
            string n=page.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string target=Path.Combine(dir,"highlight");
            await Run(config["Ocr:PdfToPpm"]??"pdftoppm",["-f",n,"-l",n,"-r","200","-scale-to","2400","-png","-singlefile",input,target],token);
            return await File.ReadAllBytesAsync(target+".png",token);
        });
    }
    public async Task CheckPdfPageAsync(DocumentContent document,int page)
    {
        if(document.Info.Mime!="application/pdf" || page is <1 or >30 || document.Data.LongLength>MaxBytes)
            throw new InvalidOperationException("Không thể kiểm tra trang PDF.");
        var folder=Path.Combine(Path.GetTempPath(),"ts-page-"+Guid.NewGuid().ToString("N"));
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        if(!await gate.WaitAsync(0))throw new InvalidOperationException("Công cụ đang bận, vui lòng thử lại.");
        try
        {
            Directory.CreateDirectory(folder);
            var pdf=Path.Combine(folder,"source.pdf");var output=Path.Combine(folder,"verify");
            await File.WriteAllBytesAsync(pdf,document.Data,timeout.Token);
            string n=page.ToString(System.Globalization.CultureInfo.InvariantCulture);
            await Run(config["Ocr:PdfToPpm"]??"pdftoppm",["-f",n,"-l",n,"-scale-to","96","-singlefile","-png",pdf,output],timeout.Token);
            if(!File.Exists(output+".png"))throw new InvalidOperationException();
        }
        catch(Exception){throw new InvalidOperationException("Chưa xác nhận được trang. Kiểm tra số trang, tệp PDF và công cụ pdftoppm.");}
        finally
        {
            gate.Release();
            try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    private static bool ValidHeader(string path,string ext)
    {
        using var stream=File.OpenRead(path); Span<byte> b=stackalloc byte[12]; int n=stream.Read(b);
        return ext switch { ".pdf"=>n>=5&&b[..5].SequenceEqual("%PDF-"u8), ".png"=>n>=8&&b[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}), ".jpg" or ".jpeg"=>n>=3&&b[0]==255&&b[1]==216&&b[2]==255, ".webp"=>n>=12&&b[..4].SequenceEqual("RIFF"u8)&&b[8..12].SequenceEqual("WEBP"u8), _=>false };
    }
    // Keep draining both pipes so a verbose native tool cannot block or exhaust host memory.
    private static async Task<string> DrainAsync(StreamReader reader,int limit,CancellationToken token)
    {
        var kept=new System.Text.StringBuilder();
        var buffer=new char[4096];
        int count;
        while((count=await reader.ReadAsync(buffer.AsMemory(),token))>0)
            if(kept.Length<limit)kept.Append(buffer,0,Math.Min(count,limit-kept.Length));
        return kept.ToString();
    }
    private async Task<string> Run(string executable,string[] args,CancellationToken ct)
    {
        var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8};
        foreach(var a in args) info.ArgumentList.Add(a);
        // Do not let a single large OCR operation saturate all cores in the demo server.
        info.Environment["OMP_THREAD_LIMIT"]="2";
        Trace("native-tool-start");
        using var p=Process.Start(info)??throw new InvalidOperationException("Không khởi động được công cụ OCR.");
        try
        {
            var output=DrainAsync(p.StandardOutput,40000,ct); var error=DrainAsync(p.StandardError,0,ct);
            await p.WaitForExitAsync(ct); await Task.WhenAll(output,error);
            Trace("native-tool-exit-"+p.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if(p.ExitCode!=0) throw new InvalidOperationException("Công cụ OCR/PDF không xử lý được tệp. Kiểm tra định dạng và gói ngôn ngữ vie+eng.");
            return await output;
        }
        finally
        {
            if(!p.HasExited)
            {
                try
                {
                    Trace("native-tool-cancel");
                    p.Kill(true);
                    using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await p.WaitForExitAsync(cleanup.Token);
                }
                catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception or OperationCanceledException)
                { Trace("native-tool-cleanup-incomplete"); }
            }
        }
    }
}

