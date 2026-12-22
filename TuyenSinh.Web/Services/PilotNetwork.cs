using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace TuyenSinh.Web.Services;

/// <summary>Explicit Kestrel listener for an isolated teaching network. No forwarded headers or wildcard hosts.</summary>
public sealed record PilotNetwork(Uri Origin,IPAddress Bind,System.Net.IPNetwork Clients)
{
    public static PilotNetwork Parse(string origin,string bind,string clients)
    {
        static bool PrivateV4(IPAddress ip)
        {
            if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=ip.GetAddressBytes();
            return b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31) || (b[0]==192 && b[1]==168);
        }
        if(!Uri.TryCreate(origin,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps ||
           uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4) || uri.Port<=0 ||
           uri.UserInfo.Length>0 || uri.AbsolutePath!="/" || uri.Query.Length>0 || uri.Fragment.Length>0 ||
           origin.Contains('*') || origin.Contains('\\') || !uri.IsDefaultPort && uri.Port<1024)
            throw new InvalidOperationException("Địa chỉ thử nội bộ cần HTTPS và tên máy cụ thể, dùng cổng 443 hoặc từ 1024 trở lên.");
        if(!IPAddress.TryParse(bind,out var ip) || ip.AddressFamily!=AddressFamily.InterNetwork || bind!=ip.ToString() ||
           !System.Net.IPNetwork.TryParse(clients,out var subnet) || subnet.BaseAddress.AddressFamily!=AddressFamily.InterNetwork)
            throw new InvalidOperationException("Cần một IPv4 cụ thể và mạng CIDR IPv4 hợp lệ.");
        if(ip.Equals(IPAddress.Loopback))
        {
            if(clients!="127.0.0.1/32" || uri.Host!="127.0.0.1")throw new InvalidOperationException("Chế độ thử một máy chỉ dùng 127.0.0.1.");
        }
        else
        {
            if(!PrivateV4(ip) || subnet.PrefixLength<16 || !PrivateV4(subnet.BaseAddress) ||
               uri.IsLoopback || (uri.HostNameType==UriHostNameType.IPv4 && uri.Host!=bind))
                throw new InvalidOperationException("Cần IPv4 nội bộ và mạng máy khách riêng từ /16 đến /32.");
        }
        return new(uri,ip,subnet);
    }

    public static string ClientKey(HttpContext context,bool pilot)
    {
        if(!pilot)return "classroom";
        var addr=context.Connection.RemoteIpAddress;
        return addr is null?"unavailable":(addr.IsIPv4MappedToIPv6?addr.MapToIPv4():addr).ToString();
    }

    public bool Accept(HttpContext context)
    {
        static IPAddress? V4(IPAddress? ip)=>ip?.IsIPv4MappedToIPv6==true?ip.MapToIPv4():ip;
        var peer=V4(context.Connection.RemoteIpAddress);
        var req=context.Request;
        if(!req.IsHttps || !Bind.Equals(V4(context.Connection.LocalIpAddress)) || context.Connection.LocalPort!=Origin.Port ||
           peer is null || !Clients.Contains(peer) ||
           !string.Equals(req.Host.Host,Origin.Host,StringComparison.OrdinalIgnoreCase) || (req.Host.Port??443)!=Origin.Port)return false;
        var source=req.Headers.Origin;
        if(source.Count==0)return (HttpMethods.IsGet(req.Method)||HttpMethods.IsHead(req.Method)) &&
            !req.Headers.ContainsKey("Upgrade");
        return source.Count==1 && string.Equals(source[0],Origin.GetLeftPart(UriPartial.Authority),StringComparison.OrdinalIgnoreCase);
    }

    public static PilotNetwork? Configure(WebApplicationBuilder builder)
    {
        static string Env(string key)=>Environment.GetEnvironmentVariable("TUYENSINH_PILOT_"+key)??"";
        string url=Env("ORIGIN"),bind=Env("BIND"),network=Env("CLIENTS"),path=Env("PFX"),password=Env("PFX_PASSWORD");
        if(new[]{url,bind,network,path,password}.All(string.IsNullOrEmpty))return null;
        if(!builder.Environment.IsProduction() ||
           !string.Equals(Environment.GetEnvironmentVariable("TUYENSINH_STORE_PROVIDER"),"SqlServer",StringComparison.OrdinalIgnoreCase) ||
           !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TUYENSINH_ADMIN_ACTIVATION")) ||
           !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TUYENSINH_ACCEPTANCE_DB")) ||
           builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any() ||
           !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_FORWARDEDHEADERS_ENABLED")))
            throw new InvalidOperationException("Thử nội bộ cần Production, SQL Server và quản trị đã kích hoạt. Không dùng thêm endpoint, proxy hay kho nghiệm thu.");
        var policy=Parse(url,bind,network);
        if(!Path.IsPathFullyQualified(path)||!File.Exists(path)||string.IsNullOrWhiteSpace(password) ||
            Path.GetFullPath(path).StartsWith(Path.GetFullPath(builder.Environment.ContentRootPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Đặt chứng thư PFX có mật khẩu ở đường dẫn tuyệt đối ngoài thư mục ứng dụng.");
        var certificate=new X509Certificate2(path,password,OperatingSystem.IsWindows()?X509KeyStorageFlags.DefaultKeySet:X509KeyStorageFlags.EphemeralKeySet);
        if(!certificate.HasPrivateKey || certificate.NotBefore.ToUniversalTime()>DateTime.UtcNow ||
           certificate.NotAfter.ToUniversalTime()<=DateTime.UtcNow ||
           !certificate.MatchesHostname(policy.Origin.Host,false,false))
            throw new InvalidOperationException("Chứng thư không dùng được cho tên máy nội bộ hoặc đã hết hạn.");
        builder.WebHost.PreferHostingUrls(false);
        builder.WebHost.ConfigureKestrel(k=>k.Listen(policy.Bind,policy.Origin.Port,listen=>listen.UseHttps(certificate)));
        builder.Services.AddAntiforgery(options=>options.Cookie.SecurePolicy=CookieSecurePolicy.Always);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics",LogLevel.Warning);
        return policy;
    }
}
