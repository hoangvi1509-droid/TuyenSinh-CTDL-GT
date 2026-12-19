using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using TuyenSinh.Web.Components;
using TuyenSinh.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
// Accounts created at run time (candidate sign-up, admin-created staff) are kept in the same SQLite file.
builder.Services.AddSingleton(sp=>new DemoAccounts(TimeProvider.System,sp.GetRequiredService<SqliteWorkspaceStore>()));
builder.Services.AddScoped<AuthenticationStateProvider, DemoRevalidatingStateProvider>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options => {
    options.Cookie.Name="TuyenSinhBTL.V22.Session";
    options.Cookie.HttpOnly=true;
    options.Cookie.SameSite=SameSiteMode.Strict;
    options.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest; // HTTP loopback demo only
    options.LoginPath="/login";options.AccessDeniedPath="/denied";
    options.ExpireTimeSpan=DemoAccounts.SessionDuration;options.SlidingExpiration=false;
    options.Events.OnValidatePrincipal=async context=>{
        var accounts=context.HttpContext.RequestServices.GetRequiredService<DemoAccounts>();
        if(context.Principal is null||!accounts.IsActive(context.Principal)) {context.RejectPrincipal();await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);}
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options=>{
    options.RejectionStatusCode=429;
    options.AddFixedWindowLimiter("demo-login",o=>{o.PermitLimit=12;o.Window=TimeSpan.FromMinutes(1);o.QueueLimit=0;});
    options.AddFixedWindowLimiter("demo-register",o=>{o.PermitLimit=6;o.Window=TimeSpan.FromMinutes(10);o.QueueLimit=0;});
});
builder.Services.AddSingleton<LocalOcrService>();
// Transcript auto-fill: Claude vision when ANTHROPIC_API_KEY (or Ai:AnthropicApiKey) is set and the person agrees; otherwise local Tesseract.
builder.Services.AddSingleton(sp=>new TranscriptAutoFill(sp.GetRequiredService<IConfiguration>(),sp.GetRequiredService<LocalOcrService>(),new HttpClient{Timeout=TimeSpan.FromSeconds(90)}));
// Separate store so an old V2.1 process cannot accidentally open the same demo file.
var storePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TuyenSinhBTL","v22","admissions.sqlite3");
// The acceptance runner sets a unique path in its own temporary directory. No migration or deletion of the regular store.
var acceptancePath=Environment.GetEnvironmentVariable("TUYENSINH_ACCEPTANCE_DB");
if(!string.IsNullOrWhiteSpace(acceptancePath))
{
    if(!Path.IsPathFullyQualified(acceptancePath)||Path.GetFileName(acceptancePath)!="acceptance.sqlite3")
        throw new InvalidOperationException("Đường dẫn kho nghiệm thu phải tuyệt đối và có tên acceptance.sqlite3.");
    storePath=acceptancePath;
}
builder.Services.AddSingleton(new SqliteWorkspaceStore(storePath));
builder.Services.AddSingleton<CandidateWorkspace>();
var app = builder.Build();
app.Use(async (context,next) => {
    var ip=context.Connection.RemoteIpAddress;
    if(ip is null || !System.Net.IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6?ip.MapToIPv4():ip)) { context.Response.StatusCode=403; return; }
    // Reject unexpected Host to reduce DNS rebinding exposure of the local demo.
    string host=context.Request.Host.Host;
    if(host is not ("localhost" or "127.0.0.1" or "[::1]" or "::1")) {context.Response.StatusCode=403;return;}
    context.Response.Headers["X-Content-Type-Options"]="nosniff";
    context.Response.Headers["Referrer-Policy"]="no-referrer";
    if(!context.Request.Path.StartsWithSegments("/_framework"))context.Response.Headers["Cache-Control"]="no-store";
    await next(context);
});
app.UseStaticFiles();app.UseRouting();app.UseAuthentication();app.UseAuthorization();app.UseRateLimiter();app.UseAntiforgery();
app.MapGet("/login", AuthPages.Login).AllowAnonymous();
app.MapPost("/login", AuthPages.SignIn).AllowAnonymous().RequireRateLimiting("demo-login");
app.MapGet("/register", AuthPages.Register).AllowAnonymous();
app.MapPost("/register", AuthPages.SignUp).AllowAnonymous().RequireRateLimiting("demo-register");
app.MapGet("/logout", AuthPages.Logout).RequireAuthorization();
app.MapPost("/logout", AuthPages.SignOut).RequireAuthorization();
app.MapGet("/denied", AuthPages.Denied).AllowAnonymous();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
