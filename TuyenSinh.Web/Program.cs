using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using TuyenSinh.Web.Components;
using TuyenSinh.Web.Services;

// A Windows image decoder failure must terminate only its short-lived worker.
if(args.Length==1 && args[0]=="--document-image-worker")
{
    Environment.ExitCode=DocumentImage.RunWorker();return;
}
var builder = WebApplication.CreateBuilder(args);
RuntimeTrace.Configure(builder.Configuration,builder.Environment.IsDevelopment());
RuntimeTrace.Write("host-start");
AppDomain.CurrentDomain.UnhandledException+=(_,e)=>RuntimeTrace.Write("host-unhandled-"+e.ExceptionObject.GetType().Name);
AppDomain.CurrentDomain.ProcessExit+=(_,_)=>RuntimeTrace.Write("host-process-exit-"+Environment.ExitCode);
DocumentImage.IsolateOnWindows();
var pilot=PilotNetwork.Configure(builder);
// Allow brief pauses in a local browser/Visual Studio without changing session lifetime.
builder.Services.AddRazorComponents().AddInteractiveServerComponents(options =>
{
    options.DisconnectedCircuitRetentionPeriod=TimeSpan.FromMinutes(5);
}).AddHubOptions(options =>
{
    options.ClientTimeoutInterval=TimeSpan.FromSeconds(60);
    options.HandshakeTimeout=TimeSpan.FromSeconds(30);
    options.KeepAliveInterval=TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<CircuitHandler, ConnectionDiagnostics>();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddDataProtection();
builder.Services.AddSingleton(sp=>new DemoAccounts(TimeProvider.System,sp.GetRequiredService<SqliteWorkspaceStore>(),
    sp.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),Environment.GetEnvironmentVariable("TUYENSINH_ADMIN_ACTIVATION")));
builder.Services.AddSingleton<IntakeAccess>();
builder.Services.AddScoped<AuthenticationStateProvider, DemoRevalidatingStateProvider>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options => {
    options.Cookie.Name="TuyenSinhBTL.V22.Session";
    options.Cookie.HttpOnly=true;
    options.Cookie.SameSite=SameSiteMode.Strict;
    options.Cookie.SecurePolicy=pilot is null?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always;
    options.LoginPath="/login";options.AccessDeniedPath="/denied";
    options.Events.OnRedirectToLogin=context=> { context.Response.Redirect(context.Request.Path.StartsWithSegments("/candidate/ho-so")?"/":context.RedirectUri);return Task.CompletedTask; };
    options.ExpireTimeSpan=DemoAccounts.SessionDuration;options.SlidingExpiration=false;
    options.Events.OnValidatePrincipal=async context=>{
        var accounts=context.HttpContext.RequestServices.GetRequiredService<DemoAccounts>();
        if(context.Principal is null||!accounts.IsActive(context.Principal)) {context.RejectPrincipal();await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);}
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options=>{
    options.RejectionStatusCode=429;
    // A busy workstation in the pilot must not exhaust the entire room's allowance.
    // Only use the peer established by Kestrel, after the pilot network check.
    void Limit(string name,int count)=>options.AddPolicy<string>(name,context=>
        RateLimitPartition.GetFixedWindowLimiter(PilotNetwork.ClientKey(context,pilot is not null),
            _=>new FixedWindowRateLimiterOptions{PermitLimit=count,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));
    Limit("activate-officer",10);
    Limit("demo-login",12);
    Limit("candidate-access",12);
    Limit("candidate-start",10);
    Limit("candidate-password",6);
    Limit("issue-recovery",10);
    Limit("candidate-activate",12);
    options.OnRejected=async (rejection,token)=>{
        rejection.HttpContext.RequestServices.GetRequiredService<RegistrationMonitor>()
            .RejectedByLimiter(rejection.HttpContext);
        var response=rejection.HttpContext.Response;
        response.Headers["Retry-After"]="60";
        response.ContentType="text/plain; charset=utf-8";
        await response.WriteAsync("Đã tới giới hạn thao tác. Hãy đợi một phút rồi thử lại.",token);
    };
});
builder.Services.AddSingleton<LocalOcrService>();
builder.Services.AddSingleton(new CandidateStartOtp(TimeProvider.System));
builder.Services.AddSingleton(new RegistrationMonitor(TimeProvider.System));
// Cloud OCR is disabled by default and only available for explicitly consented synthetic practice images.
builder.Services.AddHttpClient("TranscriptPractice", c=>{ c.Timeout=TimeSpan.FromSeconds(300); c.MaxResponseContentBufferSize=1024*1024; })
    .ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler { AllowAutoRedirect=false });
builder.Services.AddSingleton(sp=>new TranscriptAutoFill(sp.GetRequiredService<IConfiguration>(),
    sp.GetRequiredService<LocalOcrService>(),sp.GetRequiredService<IHttpClientFactory>().CreateClient("TranscriptPractice")));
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
var provider=Environment.GetEnvironmentVariable("TUYENSINH_STORE_PROVIDER")??"Sqlite";
SqliteWorkspaceStore store;
if(provider.Equals("SqlServer",StringComparison.OrdinalIgnoreCase))
{
    if(!string.IsNullOrWhiteSpace(acceptancePath))throw new InvalidOperationException("Không chạy SQL Server với đường dẫn SQLite nghiệm thu.");
    store=SqliteWorkspaceStore.ForSqlServer(Environment.GetEnvironmentVariable("TUYENSINH_WEB_SQLSERVER")??"");
    // Fail closed at startup. Never open the normal SQLite file if SQL is selected.
    try{_=store.LoadOrCreate();}
    catch(Exception){throw new InvalidOperationException("Không khởi tạo được kho SQL demo. Kiểm tra server, database riêng, quyền và cấu hình.");}
}
else if(provider.Equals("Sqlite",StringComparison.OrdinalIgnoreCase))store=new SqliteWorkspaceStore(storePath);
else throw new InvalidOperationException("TUYENSINH_STORE_PROVIDER chỉ nhận Sqlite hoặc SqlServer.");
Console.WriteLine("Storage provider: "+store.Provider);
if(provider.Equals("Sqlite",StringComparison.OrdinalIgnoreCase))_=store.LoadOrCreate();
builder.Services.AddSingleton(store);
builder.Services.AddSingleton<IntakeDirectory>();
builder.Services.AddSingleton<CandidateWorkspace>();
builder.Services.AddSingleton<StaffReviewWorkflow>();
var app = builder.Build();
app.Lifetime.ApplicationStarted.Register(()=>RuntimeTrace.Write("host-started"));
app.Lifetime.ApplicationStopping.Register(()=>RuntimeTrace.Write("host-stopping"));
app.Lifetime.ApplicationStopped.Register(()=>RuntimeTrace.Write("host-stopped"));
var accounts=app.Services.GetRequiredService<DemoAccounts>();
if(pilot is not null)
{
    accounts.CheckPilotAdministrator();
    Console.WriteLine("V9.3 · Thử nội bộ HTTPS · Chỉ dùng hồ sơ mô phỏng.");
}
app.Use(async (context,next) => {
    if(pilot is not null)
    {
        if(!pilot.Accept(context)){context.Response.StatusCode=403;return;}
        context.Response.Headers["X-Frame-Options"]="DENY";
        context.Response.Headers["Cross-Origin-Resource-Policy"]="same-origin";
        context.Response.Headers["Permissions-Policy"]="camera=(), microphone=(), geolocation=()";
        context.Response.Headers["Content-Security-Policy"]="frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    }
    else
    {
        var ip=context.Connection.RemoteIpAddress;
        if(ip is null || !System.Net.IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6?ip.MapToIPv4():ip)){context.Response.StatusCode=403;return;}
        string host=context.Request.Host.Host;
        if(host is not ("localhost" or "127.0.0.1" or "[::1]" or "::1")){context.Response.StatusCode=403;return;}
    }
    context.Response.Headers["X-Content-Type-Options"]="nosniff";
    // A same-origin browser form needs its Origin on POST. Keep lookup URLs out of referrers.
    context.Response.Headers["Referrer-Policy"]=pilot is not null && !context.Request.Path.StartsWithSegments("/print")
        ?"same-origin":"no-referrer";
    if(!context.Request.Path.StartsWithSegments("/_framework"))context.Response.Headers["Cache-Control"]="no-store";
    await next(context);
});
app.UseStaticFiles();app.UseRouting();app.UseAuthentication();app.UseAuthorization();app.UseRateLimiter();app.UseAntiforgery();
app.MapGet("/documents/upload-token",DocumentUploadEndpoints.Token).RequireAuthorization();
app.MapPost("/documents/upload",DocumentUploadEndpoints.Handle).RequireAuthorization();
app.MapGet("/selection/list.xlsx",SelectionDocuments.ListFile).RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Admin));
app.MapGet("/selection/letter.pdf",SelectionDocuments.LetterFile).RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Candidate));
app.MapGet("/print/sheet",ApplicationPrinting.Sheet).RequireAuthorization();
app.MapGet("/print/lookup",ApplicationPrinting.Lookup).AllowAnonymous();
app.MapGet("/", AuthPages.CandidateLanding).AllowAnonymous();
app.MapGet("/candidate/recover",AuthPages.ForgotPassword).AllowAnonymous();
app.MapPost("/candidate/recover",AuthPages.ResetPassword).AllowAnonymous()
    .WithMetadata(new CandidatePortalEndpoint()).RequireRateLimiting("candidate-password");
app.MapGet("/candidate/sessions",AuthPages.CandidateSessions)
    .RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Candidate));
app.MapPost("/candidate/sessions",AuthPages.EndCandidateSessions)
    .RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Candidate));
app.MapGet("/candidate/password",AuthPages.CandidatePassword)
    .RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Candidate));
app.MapPost("/candidate/password",AuthPages.ChangePassword)
    .RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Candidate))
    .WithMetadata(new CandidatePortalEndpoint()).RequireRateLimiting("candidate-password");
app.MapGet("/candidate", AuthPages.CandidateLanding).AllowAnonymous();
app.MapPost("/candidate/start", AuthPages.StartCandidate).AllowAnonymous().WithMetadata(new CandidatePortalEndpoint()).RequireRateLimiting("candidate-start");
app.MapPost("/candidate/confirm-start", AuthPages.ConfirmCandidate).AllowAnonymous().WithMetadata(new CandidatePortalEndpoint()).RequireRateLimiting("candidate-activate");
app.MapGet("/admin/candidate-recovery",AuthPages.RecoveryDesk)
    .RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Admin));
app.MapPost("/admin/candidate-recovery",AuthPages.GrantRecovery)
    .RequireAuthorization(p=>p.RequireRole(AdmissionRoles.Admin)).RequireRateLimiting("issue-recovery");
app.MapGet("/admin/candidate-roster",AuthPages.RosterPage).RequireAuthorization(policy=>policy.RequireRole(AdmissionRoles.Admin));
app.MapPost("/admin/candidate-roster",AuthPages.IssueRoster).RequireAuthorization(policy=>policy.RequireRole(AdmissionRoles.Admin));
app.MapGet("/admin/candidate-roster/template",AuthPages.RosterTemplate).RequireAuthorization(policy=>policy.RequireRole(AdmissionRoles.Admin));
app.MapPost("/candidate/access", AuthPages.AccessCandidate).AllowAnonymous().WithMetadata(new CandidatePortalEndpoint()).RequireRateLimiting("candidate-access");
app.MapGet("/activate", AuthPages.Activation).AllowAnonymous();
app.MapPost("/activate", AuthPages.Enroll).AllowAnonymous().RequireRateLimiting("activate-officer");
app.MapGet("/login", AuthPages.Login).AllowAnonymous();
app.MapPost("/login", AuthPages.SignIn).AllowAnonymous().RequireRateLimiting("demo-login");
app.MapGet("/logout", AuthPages.Logout).RequireAuthorization();
app.MapPost("/logout", AuthPages.SignOut).RequireAuthorization();
app.MapGet("/denied", AuthPages.Denied).AllowAnonymous();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();

