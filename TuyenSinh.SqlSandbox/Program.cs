using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Text.RegularExpressions;
using TuyenSinh.SqlSandbox;

if(args.Length>0 && args[0] is "--backup-web" or "--restore-web" or "--backup-due" or "--backup-watch" or "--restore-latest")
    return await WebBackup.RunAsync(args);

// Không nhận đường dẫn file hoặc database đích. Luôn tạo một DB mới có tên ngẫu nhiên.
if(args.Length!=1 || args[0] is not ("--demo" or "--verify"))
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project TuyenSinh.SqlSandbox -- --demo|--verify");
    return 2;
}
var raw=Environment.GetEnvironmentVariable("TUYENSINH_SQLSERVER");
if(string.IsNullOrWhiteSpace(raw))
{
    Console.Error.WriteLine("Thiếu biến môi trường TUYENSINH_SQLSERVER (chuỗi kết nối local, Database=master hoặc bỏ qua Database).");
    return 2;
}
try
{
    var settings=SandboxConnection.Create(raw);
    await SandboxConnection.WaitAsync(settings.Master);
    var options=new DbContextOptionsBuilder<SandboxContext>().UseSqlServer(settings.Target).Options;
    Func<SandboxContext> open=()=>new(options);
    using var fixture=SqliteFixture.Create();
    var source=fixture.Read();
    Console.WriteLine($"PASS SQLite read-only fixture: v{source.Version}; {source.Access.Count} access metadata, {source.Drafts.Count} draft, {source.Documents.Count} documents, {source.Ocr.Count} OCR, {source.Activity.Count} activity");
    await using(var db=open())
    {
        await db.Database.MigrateAsync();
        Console.WriteLine("PASS SQL Server migration UP: "+settings.Database);
        if(args[0]=="--verify")
        {
            try {await FixtureImporter.ImportAsync(db,source,true);throw new InvalidOperationException("Đối chiếu lỗi: thiếu lỗi giả lập.");}
            catch(FixtureImporter.InjectedFailure) { }
            db.ChangeTracker.Clear();
            if(await db.Applications.AnyAsync() || await db.Batches.AnyAsync() || await db.SqliteManifests.AnyAsync() ||
               await db.ImportedDocuments.AnyAsync() || await db.ImportedDrafts.AnyAsync() || await db.ImportedSnapshots.AnyAsync() ||
               await db.ImportedAccessRows.AnyAsync() || await db.ImportedOcrRows.AnyAsync() || await db.ImportedActivities.AnyAsync() ||
               await db.Periods.AnyAsync() || await db.Subjects.AnyAsync() || await db.Versions.AnyAsync() || await db.Years.AnyAsync() ||
               await db.Scores.AnyAsync() || await db.Queue.AnyAsync() || await db.Reviews.AnyAsync() || await db.Checks.AnyAsync() || await db.Audit.AnyAsync())
                throw new InvalidOperationException("Đối chiếu lỗi: import rollback không nguyên tử.");
            Console.WriteLine("PASS injected fault after BLOB/archive: entire import rolled back (18 tables)");
        }
        var result=await FixtureImporter.ImportAsync(db,source);
        Console.WriteLine($"PASS import: {result.Applications} hồ sơ, {result.Queue} FIFO, {result.Scores} ô điểm (gồm NULL), {result.Reviews} review, {result.Audit} audit, thiếu snapshot lịch sử={result.MissingReviewSnapshots}");
    }
    await using(var db=open())
    {
        var replay=await FixtureImporter.ImportAsync(db,fixture.Read());
        if(!replay.Replayed || replay.MissingReviewSnapshots==0)throw new InvalidOperationException("Replay/legacy fixture chưa đạt.");
        Console.WriteLine("PASS replay idempotent; full source archive, BLOB SHA256, OCR and journal matched");
    }
    if(args[0]=="--verify")
    {
        await RelationalChecks.RunAsync(open,source);
        await NativeWorkflowChecks.RunAsync(open,source);
        await DetailedWorkflowChecks.RunAsync(open,source);
        await WebStoreChecks.RunAsync(settings.Master,fixture,source);
        // Chỉ DB được tạo ngẫu nhiên trong tiến trình này; không cho chọn DB bên ngoài.
        await using(var db=open())
        {
            await db.GetService<IMigrator>().MigrateAsync("0");
            var applied=await db.Database.GetAppliedMigrationsAsync();
            if(applied.Any())throw new InvalidOperationException("Migration DOWN chưa sạch.");
            await db.Database.MigrateAsync();
            if(await db.Applications.AnyAsync() || await db.Leases.AnyAsync() || await db.WorkflowEvents.AnyAsync() || await db.WorkflowResults.AnyAsync() || await db.NativeForms.AnyAsync() || await db.NativeDrafts.AnyAsync() || await db.NativeDocuments.AnyAsync() || await db.NativeOcrRows.AnyAsync())throw new InvalidOperationException("Migration UP lại không trống.");
            await FixtureImporter.ImportAsync(db,fixture.Read());
            Console.WriteLine("PASS migration DOWN/UP lại và import lại trên sandbox");
        }
    }
    fixture.AssertUnchanged();
    Console.WriteLine("PASS SQLite source file SHA-256 unchanged; no live store opened");
    Console.WriteLine("SQL SANDBOX PASS; bản web V4.8 và kho SQLite không thay đổi.");
    return 0;
}
catch(Exception e)
{
    // Không in chuỗi kết nối, dữ liệu khai báo hoặc exception chain đầy đủ.
    if(e is SqlException sql)Console.Error.WriteLine("SQL Server lỗi: "+sql.Number);
    else if(e is DbUpdateException update && update.InnerException is SqlException inner)
        Console.Error.WriteLine("SQL update lỗi: "+inner.Number);
    else if(e is (InvalidOperationException or InvalidDataException) && e.Message.StartsWith("Đối chiếu lỗi:",StringComparison.Ordinal))
        Console.Error.WriteLine(e.Message);
    else Console.Error.WriteLine("SQL sandbox chưa đạt: "+e.GetType().Name);
    return 1;
}

internal static class SandboxConnection
{
    internal sealed record Connections(string Master,string Target,string Database);
    internal static Connections Create(string raw)
    {
        var builder=new SqlConnectionStringBuilder(raw);
        string source=builder.DataSource.Trim();
        // Chỉ instance local. Không chấp nhận alias, hostname bên ngoài, file DB attach hoặc user DB.
        if(!Regex.IsMatch(source,@"^(?:(?:tcp:)?(?:127\.0\.0\.1|localhost)(?:,\d{1,5})?|(?:localhost|\.)\\[A-Za-z0-9_]+|\(localdb\)\\MSSQLLocalDB)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
            throw new ArgumentException("SQL Server phải dùng loopback hoặc instance cục bộ.");
        if(!string.IsNullOrWhiteSpace(builder.AttachDBFilename) || !string.IsNullOrWhiteSpace(builder.FailoverPartner) ||
            (!string.IsNullOrWhiteSpace(builder.InitialCatalog) && !builder.InitialCatalog.Equals("master",StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Không được chọn hoặc attach cơ sở dữ liệu thật.");
        builder.InitialCatalog="master";builder.ConnectTimeout=3;builder.ConnectRetryCount=0;
        var master=builder.ConnectionString;
        string name="TuyenSinhSandbox_"+Guid.NewGuid().ToString("N");
        builder.InitialCatalog=name;builder.ConnectTimeout=15;
        return new(master,builder.ConnectionString,name);
    }
    internal static async Task WaitAsync(string master)
    {
        for(int attempt=0;attempt<40;attempt++)
        {
            try{await using var c=new SqlConnection(master);await c.OpenAsync();return;}
            catch(SqlException) when(attempt<39){await Task.Delay(2000);}
        }
        throw new InvalidOperationException("SQL Server chưa sẵn sàng.");
    }
}
