using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Configuration;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

// Isolated native smoke: only synthetic repository fixture converted to JPEG by CI.
if(args.Length!=1 || !Path.GetExtension(args[0]).Equals(".jpg",StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("Supply the generated synthetic JPEG fixture.");
var config=new ConfigurationBuilder().AddEnvironmentVariables().Build();
var service=new LocalOcrService(config);
// A corrupt JPEG must leave the same service usable for a valid retry.
var broken=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".jpg");
try
{
    File.WriteAllBytes(broken,[0xff,0xd8,0xff,0xd9]);
    try
    {
        await service.ReadAsync(new Fixture(broken),1,CancellationToken.None);
        throw new Exception("Truncated JPEG was accepted.");
    }
    catch(InvalidOperationException e) when(e.Message.Contains("kích thước ảnh")){}
}
finally{File.Delete(broken);}
var result=await service.ReadAsync(new Fixture(args[0]),1,CancellationToken.None);
if(result.Text.Length==0 || result.Tsv.Length==0)
    throw new InvalidOperationException("Native OCR did not return text and coordinates.");
var fields=GradeTableOcr.ExtractAnnualTable(result.Tsv);
if(!fields.Any(f=>f.Key=="full-0" && decimal.TryParse(f.Value,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out var mark) && mark==7.8m))
    throw new InvalidOperationException("Synthetic annual marks did not preserve the expected Toan score.");
Console.WriteLine("WINDOWS JPEG OCR: PASS (real child process, annual mark 7.8)");

sealed class Fixture(string path):IBrowserFile
{
    public string Name=>Path.GetFileName(path);
    public DateTimeOffset LastModified=>DateTimeOffset.UnixEpoch;
    public long Size=>new FileInfo(path).Length;
    public string ContentType=>"image/jpeg";
    public Stream OpenReadStream(long maxAllowedSize=512000,CancellationToken cancellationToken=default)
    {
        if(Size>maxAllowedSize)throw new IOException("Fixture too large.");
        return File.OpenRead(path);
    }
}
