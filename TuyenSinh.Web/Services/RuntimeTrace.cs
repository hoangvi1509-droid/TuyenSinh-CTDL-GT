namespace TuyenSinh.Web.Services;

/// <summary>Bounded local technical diagnostics. Never write a file name, account, record or OCR text.</summary>
internal static class RuntimeTrace
{
    private static readonly object Gate=new();
    internal static bool Enabled {get;private set;}
    internal static void Configure(IConfiguration config,bool development)
    {
        Enabled=bool.TryParse(config["Ocr:Diagnostics"],out bool configured)?configured:development;
    }
    internal static void Write(string stage)
    {
        if(!Enabled)return;
        try
        {
            lock(Gate)
            {
                string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TuyenSinhBTL");
                Directory.CreateDirectory(folder);
                string path=Path.Combine(folder,"ocr-trace.log");
                if(File.Exists(path) && new FileInfo(path).Length>=128*1024)File.WriteAllText(path,"");
                File.AppendAllText(path,$"{DateTimeOffset.UtcNow:O} pid={Environment.ProcessId} {stage}{Environment.NewLine}");
            }
        }
        catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
    }
}
