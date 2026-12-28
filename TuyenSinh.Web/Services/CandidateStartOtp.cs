using System.Security.Cryptography;

namespace TuyenSinh.Web.Services;

/// <summary>Local classroom simulation only. No claim of real SMS or citizen identity verification.
/// Holds at most one challenge per invitation; a successful challenge is consumed once.</summary>
public sealed class CandidateStartOtp(TimeProvider clock)
{
    public sealed record Challenge(string Ticket,string Code);
    public sealed record Verified(int IntakeId,string Digest,string Phone);
    private sealed record Pending(string Ticket,string Code,int IntakeId,string Digest,string Phone,DateTimeOffset Expires,int Attempts);
    private readonly object gate=new();
    private readonly List<Pending> pending=[];
    public Challenge Issue(int intake,string digest,string phone)
    {
        lock(gate)
        {
            var now=clock.GetUtcNow();
            pending.RemoveAll(p=>p.Expires<=now);
            var old=pending.FirstOrDefault(p=>p.IntakeId==intake && p.Digest==digest);
            if(old is not null)return new(old.Ticket,old.Code);
            if(pending.Count>=500)throw new InvalidOperationException("Đang bận xác thực. Thử lại sau.");
            var created=new Pending(Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),RandomNumberGenerator.GetInt32(0,1000000).ToString("D6"),intake,digest,phone,now.AddMinutes(3),0);
            pending.Add(created);return new(created.Ticket,created.Code);
        }
    }
    public Verified? Confirm(string ticket,string code) => Confirm(ticket,code,out _);

    internal Verified? Confirm(string ticket,string code,out int? intake)
    {
        intake=null;
        lock(gate)
        {
            pending.RemoveAll(p=>p.Expires<=clock.GetUtcNow());
            int i=pending.FindIndex(p=>p.Ticket==ticket);
            if(i<0)return null;
            var selected=pending[i];
            intake=selected.IntakeId;
            if(selected.Attempts>=5)return null;
            if(!string.Equals(selected.Code,code,StringComparison.Ordinal))
            {
                pending[i]=selected with {Attempts=selected.Attempts+1};return null;
            }
            pending.RemoveAt(i);return new(selected.IntakeId,selected.Digest,selected.Phone);
        }
    }
}
