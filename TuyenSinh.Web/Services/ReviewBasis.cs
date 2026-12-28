using System.Data.Common;
using System.Security.Claims;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Server-created pointer to a checked page of one immutable upload.</summary>
public sealed record ReviewBasis
{
    public string FieldId {get;}
    public long FileId {get;}
    public int Page {get;}
    public string Name {get;}
    public bool IsPdf {get;}
    internal ReviewBasis(string field,StoredDocument file,int page)
    {
        FieldId=field;FileId=file.Id;Name=file.Name;Page=page;IsPdf=file.Mime=="application/pdf";
    }
}

public sealed partial class SqliteWorkspaceStore
{
    private void SaveBasis(DbConnection c,DbTransaction t,ReviewRound round,IReadOnlyList<ReviewBasis> basis,bool validateOnly=false)
    {
        foreach(var pin in basis)
        {
            var item=round.Items.SingleOrDefault(x=>x.FieldId==pin.FieldId);
            if(item is null || basis.Count(x=>x.FieldId==pin.FieldId)!=1)
                throw new InvalidOperationException("Căn cứ không khớp dòng đối chiếu hoặc bị trùng.");
            using var query=Command(c,t,$"SELECT {Metadata} FROM documents WHERE id=$i AND applicant_id=$a",
                ("$i",pin.FileId),("$a",round.ApplicantId));
            using(var r=query.ExecuteReader())
            {
                if(!r.Read())throw new InvalidOperationException("Tệp được chọn không còn trong hồ sơ.");
                var file=Info(r);
                if(!ReviewFiles.IsRelated(ReviewFileRequest.Saved(round,0,item),file) || pin.Page is <1 or >30 ||
                   (file.Mime!="application/pdf" && pin.Page!=1) || pin.Name!=file.Name)
                    throw new InvalidOperationException("Căn cứ sai hồ sơ, phiên bản, trang hoặc loại tệp.");
            }
            if(validateOnly)continue;
            Execute(c,t,"INSERT INTO review_basis(round_id,applicant_id,revision,field_id,document_id,page_no) VALUES($s,$a,$r,$f,$d,$p)",
                ("$s",round.Sequence),("$a",round.ApplicantId),("$r",round.Revision),("$f",pin.FieldId),("$d",pin.FileId),("$p",pin.Page));
        }
    }

    internal ReviewBasis? FindBasis(ReviewFileRequest request)
    {
        if(request.RoundId is null || request.Item.FieldId is not string field)return null;
        using var c=Open();using var t=BeginStore(c);
        var ws=AdmissionWorkspace.Restore(RequireVersion(c,t,request.Version));
        var round=ws.ReviewHistory(request.ApplicantId).SingleOrDefault(x=>x.Sequence==request.RoundId);
        if(round is null || round.Revision!=request.Revision || round.Time!=request.ReviewedAt || !round.Items.Contains(request.Item))
            throw new InvalidOperationException("Lần thẩm định không khớp.");
        long id;int page;
        using(var cmd=Command(c,t,"SELECT document_id,page_no FROM review_basis WHERE round_id=$s AND applicant_id=$a AND revision=$r AND field_id=$f",
            ("$s",round.Sequence),("$a",request.ApplicantId),("$r",request.Revision),("$f",field)))
        using(var r=cmd.ExecuteReader())
        {
            if(!r.Read())return null;
            id=r.GetInt64(0);page=r.GetInt32(1);
        }
        using var query=Command(c,t,$"SELECT {Metadata} FROM documents WHERE id=$i AND applicant_id=$a",("$i",id),("$a",request.ApplicantId));
        using var reader=query.ExecuteReader();
        if(!reader.Read() || !ReviewFiles.IsRelated(request,Info(reader)))throw new InvalidOperationException("Không tìm được căn cứ đã lưu.");
        var result=new ReviewBasis(field,Info(reader),page);
        reader.Close();t.Commit();return result;
    }
}
