using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;

namespace TuyenSinh.Web.Services;

public sealed record UploadPart(string Name,string Kind,byte[] Content)
{
    public const int Limit=8;
    public const int Total=30*1024*1024;
    public static string Fingerprint(byte[] data)=>Convert.ToHexString(SHA256.HashData(data));
}

public sealed partial class SqliteWorkspaceStore
{
    private void AuthorizeBatch(ClaimsPrincipal actor,DemoAccounts accounts,string id)
    {
        accounts.RequireIntake(actor,IntakeId);
        accounts.RequireDocument(actor,id);
    }

    private HashSet<string> ExistingFiles(DbConnection c,DbTransaction t,ClaimsPrincipal actor,DemoAccounts accounts,string id,int revision)
    {
        // The session is checked before the transaction. No nested transaction for permissions.
        if(actor.IsInRole(AdmissionRoles.Candidate))RequireGrant(c,t,accounts.RequireCandidate(actor));
        else RequireGrantForOfficer(c,t,actor.Identity!.Name!);
        var result=new HashSet<string>(StringComparer.Ordinal);
        using var cmd=Command(c,t,"SELECT content FROM documents WHERE applicant_id=$id AND revision=$r",("$id",id),("$r",revision));
        using var reader=cmd.ExecuteReader();
        while(reader.Read())result.Add(UploadPart.Fingerprint((byte[])reader.GetValue(0)));
        return result;
    }

    public HashSet<string> FileFingerprints(ClaimsPrincipal actor,DemoAccounts accounts,string id,int revision)
    {
        AuthorizeBatch(actor,accounts,id);
        using var c=Open();using var t=BeginStore(c,readOnly:true);
        var found=ExistingFiles(c,t,actor,accounts,id,revision);
        t.Commit();return found;
    }

    public int SaveBatch(ClaimsPrincipal actor,DemoAccounts accounts,long version,string id,int revision,IReadOnlyList<UploadPart> parts)
    {
        AuthorizeBatch(actor,accounts,id);
        if(parts.Count is <1 or >UploadPart.Limit || parts.Sum(p=>p.Content.LongLength)>UploadPart.Total)
            throw new ArgumentException("Chọn từ 1 đến 8 tệp, tổng không quá 30 MB.");
        using var c=Open();using var t=BeginStore(c);
        var applicant=RequireApplicant(c,t,version,id);
        var seen=ExistingFiles(c,t,actor,accounts,id,revision);
        foreach(var part in parts)
        {
            if(!seen.Add(UploadPart.Fingerprint(part.Content)))
                throw new InvalidOperationException("Tệp trùng nội dung trong lần chọn hoặc trên phiên bản này. Chưa lưu thêm tệp nào.");
            InsertDocument(c,t,applicant,revision,part.Kind,part.Name,part.Content);
        }
        t.Commit();return parts.Count;
    }
}
