using Microsoft.Data.SqlClient;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

/// <summary>Logical backup IDs only. SQL Server chooses the directories. Restores always target a fresh catalog.</summary>
internal static class WebBackup
{
    private static string Literal(string value)=>"N'"+value.Replace("'","''")+"'";
    private static string Folder(string value)
    {
        if(string.IsNullOrWhiteSpace(value))throw new InvalidOperationException("Chưa có thư mục mặc định của SQL Server.");
        return value.TrimEnd('/','\\')+(value.StartsWith('/')?"/":"\\");
    }

    internal static async Task<int> RunAsync(string[] args)
    {
        try
        {
            string source=Environment.GetEnvironmentVariable("TUYENSINH_WEB_SQLSERVER")??"";
            if(args[0] is "--backup-due" or "--backup-watch" or "--restore-latest")
                return await new BackupSchedule(source).Run(args);
            if(args is ["--backup-web"])
            {
                string key=await CreateAsync(source);
                Console.WriteLine("Đã sao lưu và kiểm tra CHECKSUM. Giữ mã này để phục hồi riêng.");
                Console.WriteLine("BACKUP_ID="+key);
                return 0;
            }
            if(args is ["--restore-web",string id] && Guid.TryParseExact(id,"N",out _))
            {
                string target=await RestoreAsync(source,id);
                Console.WriteLine("Đã kiểm tra bản khôi phục độc lập. Ứng dụng vẫn dùng kho cũ.");
                Console.WriteLine("RESTORED_DB="+target);
                return 0;
            }
            Console.Error.WriteLine("Dùng --backup-web hoặc --restore-web kèm mã gồm 32 ký tự hex.");return 2;
        }
        catch(SqlException error){Console.Error.WriteLine($"SQL Server lỗi {error.Number}. Kiểm tra quyền, mã bản sao và thư mục mặc định.");}
        catch(Exception){Console.Error.WriteLine("Chưa xác minh được bản sao. Kiểm tra cấu hình kho SQL demo và mã sao lưu. Giữ nguyên kho đang dùng.");}
        return 1;
    }

    private static SqlConnection Master(string source,out string catalog)
    {
        _=SqliteWorkspaceStore.ForSqlServer(source); // Same local endpoint and catalog allow-list as the Web host.
        var builder=new SqlConnectionStringBuilder(source);
        catalog=builder.InitialCatalog;
        builder.InitialCatalog="master";builder.ConnectTimeout=8;
        return new(builder.ConnectionString);
    }
    private static async Task<(string Backup,string Data,string Log)> Paths(SqlConnection db)
    {
        await using var cmd=db.CreateCommand();
        cmd.CommandText="""
            SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath')),
                   CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultDataPath')),
                   CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultLogPath'))
            """;
        await using var r=await cmd.ExecuteReaderAsync();
        if(!await r.ReadAsync())throw new InvalidOperationException();
        string data=Folder(r.GetString(1));
        return (r.IsDBNull(0)?data:Folder(r.GetString(0)),data,r.IsDBNull(2)?data:Folder(r.GetString(2)));
    }
    private static async Task Execute(SqlConnection db,string sql)
    {
        await using var cmd=db.CreateCommand();
        cmd.CommandTimeout=180;cmd.CommandText=sql;await cmd.ExecuteNonQueryAsync();
    }
    private static async Task Marker(SqlConnection db,string catalog)
    {
        await using var cmd=db.CreateCommand();
        cmd.CommandText=$"SELECT schema_version FROM [{catalog}].dbo.ts_web_marker WHERE id=1";
        if(Convert.ToInt32(await cmd.ExecuteScalarAsync())!=2)throw new InvalidOperationException();
    }
    public static async Task<string> CreateAsync(string source)
    {
        await using var db=Master(source,out string original);await db.OpenAsync();
        await Marker(db,original);
        var paths=await Paths(db);
        string id=Guid.NewGuid().ToString("N");
        string bak=Literal(paths.Backup+"TuyenSinh_"+id+".bak");
        await Execute(db,$"BACKUP DATABASE [{original}] TO DISK={bak} WITH COPY_ONLY,CHECKSUM");
        await Execute(db,$"RESTORE VERIFYONLY FROM DISK={bak} WITH CHECKSUM");
        return id;
    }

    public static async Task<string> RestoreAsync(string source,string id)
    {
        if(!Guid.TryParseExact(id,"N",out var key))throw new ArgumentException("Mã bản sao không hợp lệ.");
        await using var db=Master(source,out string original);await db.OpenAsync();
        var paths=await Paths(db);
        string bak=Literal(paths.Backup+"TuyenSinh_"+key.ToString("N")+".bak");
        await using(var header=db.CreateCommand())
        {
            header.CommandText=$"RESTORE HEADERONLY FROM DISK={bak}";
            await using var r=await header.ExecuteReaderAsync();
            if(!await r.ReadAsync() || (string)r["DatabaseName"]!=original || Convert.ToInt32(r["BackupType"])!=1 ||
                !Convert.ToBoolean(r["HasBackupChecksums"]) || await r.ReadAsync())throw new InvalidDataException();
        }
        await Execute(db,$"RESTORE VERIFYONLY FROM DISK={bak} WITH CHECKSUM");
        string target="TuyenSinhWebDemo_restore_"+Guid.NewGuid().ToString("N");
        var moves=new List<string>();
        await using(var files=db.CreateCommand())
        {
            files.CommandText=$"RESTORE FILELISTONLY FROM DISK={bak}";
            await using var r=await files.ExecuteReaderAsync();
            while(await r.ReadAsync())
            {
                string kind=(string)r["Type"];
                if(kind is not ("D" or "L"))throw new InvalidDataException();
                string location=(kind=="D"?paths.Data:paths.Log)+target+"_"+moves.Count+
                    (kind=="L"?".ldf":moves.Count==0?".mdf":".ndf");
                moves.Add("MOVE "+Literal((string)r["LogicalName"])+" TO "+Literal(location));
            }
        }
        if(moves.Count<2)throw new InvalidDataException();
        await Execute(db,$"RESTORE DATABASE [{target}] FROM DISK={bak} WITH CHECKSUM,RECOVERY,"+string.Join(",",moves));
        await Marker(db,target);
        await using var check=db.CreateCommand();
        check.CommandTimeout=180;
        check.CommandText=$"DBCC CHECKDB ([{target}]) WITH NO_INFOMSGS,ALL_ERRORMSGS";
        await using var results=await check.ExecuteReaderAsync();
        do{if(await results.ReadAsync())throw new InvalidDataException();}while(await results.NextResultAsync());
        return target;
    }
}
