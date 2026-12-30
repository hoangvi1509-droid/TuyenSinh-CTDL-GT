using System.Text.Json;
using Microsoft.Data.SqlClient;
using TuyenSinh.Web.Services;

namespace TuyenSinh.SqlSandbox;

/// <summary>Local maintenance account only. A verified backup is the only event that advances the schedule.</summary>
internal sealed class BackupSchedule
{
    internal sealed record Entry(string Id,DateTimeOffset VerifiedUtc);
    private readonly string source,ledger;
    private readonly TimeProvider clock;
    internal BackupSchedule(string source,string? root=null,TimeProvider? clock=null)
    {
        _=SqliteWorkspaceStore.ForSqlServer(source);
        this.source=source;
        this.clock=clock??TimeProvider.System;
        var config=new SqlConnectionStringBuilder(source);
        // Never persist the connection string or credentials.
        var instance=Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(config.DataSource.Trim().ToLowerInvariant()));
        root??=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!Path.IsPathFullyQualified(root))throw new InvalidOperationException();
        var folder=Path.Combine(root,"TuyenSinhBTL","maintenance",instance);
        Directory.CreateDirectory(folder);
        ledger=Path.Combine(folder,config.InitialCatalog+".json");
    }

    private Entry? Latest()
    {
        if(!File.Exists(ledger))return null;
        var item=JsonSerializer.Deserialize<Entry>(File.ReadAllText(ledger));
        if(item is null || !Guid.TryParseExact(item.Id,"N",out _) || item.VerifiedUtc==default ||
            item.VerifiedUtc>clock.GetUtcNow())throw new InvalidDataException();
        return item;
    }

    internal async Task<(Entry Item,bool Created)> RunDue(int hours)
    {
        if(hours is <1 or >168)throw new ArgumentOutOfRangeException(nameof(hours));
        // Keep the lock through verification. A racing launcher must not create a second copy.
        using var gate=new FileStream(ledger+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        var old=Latest();
        if(old!=null && clock.GetUtcNow()<old.VerifiedUtc.AddHours(hours))return (old,false);
        string id=await WebBackup.CreateAsync(source);
        var entry=new Entry(id,clock.GetUtcNow());
        string temp=ledger+"."+id+".tmp";
        try
        {
            await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(entry));
            File.Move(temp,ledger,true);
        }
        catch
        {
            Console.Error.WriteLine("VERIFIED_UNRECORDED_BACKUP_ID="+id);
            throw;
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
        return (entry,true);
    }

    internal Task<string> RestoreLatest()
        =>WebBackup.RestoreAsync(source,(Latest()??throw new InvalidOperationException()).Id);

    internal async Task<int> Run(string[] args)
    {
        if(args is ["--restore-latest"])
        {
            Console.WriteLine("RESTORED_DB="+await RestoreLatest());
            return 0;
        }
        if(args.Length!=2 || !int.TryParse(args[1],out int hours) || hours is <1 or >168)
        {
            Console.Error.WriteLine("Chọn --backup-due hoặc --backup-watch kèm số giờ từ 1 đến 168.");
            return 2;
        }
        using var shutdown=new CancellationTokenSource();
        void Stop(object? sender,ConsoleCancelEventArgs e){e.Cancel=true;shutdown.Cancel();}
        Console.CancelKeyPress+=Stop;
        try
        {
            while(!shutdown.IsCancellationRequested)
            {
                var (item,created)=await RunDue(hours);
                Console.WriteLine(created?"BACKUP_VERIFIED":"BACKUP_NOT_DUE");
                Console.WriteLine("BACKUP_ID="+item.Id);
                var next=item.VerifiedUtc.AddHours(hours);
                Console.WriteLine("NEXT_UTC="+next.ToString("O"));
                if(args[0]!="--backup-watch")break;
                var delay=next-clock.GetUtcNow();
                if(delay>TimeSpan.Zero)await Task.Delay(delay,shutdown.Token);
            }
        }
        catch(OperationCanceledException) when(shutdown.IsCancellationRequested){return 0;}
        finally{Console.CancelKeyPress-=Stop;}
        return 0;
    }
}
