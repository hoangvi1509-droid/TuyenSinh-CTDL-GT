using System.Data.Common;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

/// <summary>Transcription of the shipped images. Never copy the submitted marks or trust a file name.</summary>
public static class PracticeReview
{
    public static ExtendedEvidence Transcription(PracticeCase sample)
    {
        bool a=sample==PracticeCase.MinhAnh;
        var original=PracticeProfiles.Create(sample,"REFERENCE");
        var form=original.Exam;
        decimal[][] first=[
            [7.8m,8.7m,8.6m,7.9m,8m,7.8m,7.5m,8.3m,9.2m,8.3m],
            [8m,8.7m,8.6m,8.1m,8.2m,8m,7.7m,8.5m,9.4m,8.5m],
            [8.2m,8.7m,8.6m,8.3m,8.4m,8.2m,7.9m,8.8m,9.7m,8.8m]];
        decimal[][] second=[
            [8.1m,8.4m,9.2m,8.2m,7.7m,8.1m,8.1m,8.6m,8.9m,8.6m],
            [8.3m,8.4m,9.2m,8.4m,7.9m,8.3m,8.3m,8.8m,9.1m,8.8m],
            [8.5m,8.4m,9.2m,8.6m,8.1m,8.5m,8.5m,9.1m,9.4m,9.1m]];
        for(int i=0;i<3;i++)
            for(int j=0;j<10;j++)
            {
                form.Years[i].Term1Marks[j]=first[i][j];
                form.Years[i].Term2Marks[j]=second[i][j];
            }
        if(!a)
        {
            form.Years[2].Term1Marks[0]=7.3m;
            form.Years[2].Term2Marks[0]=7.6m;
            form.Years[2].Marks[0]=7.5m;
        }
        return new()
        {
            TranscriptName=original.Name, TranscriptBirth=a?original.Birth:"2008-03-18",
            TranscriptSex=form.Sex, TranscriptBirthplace=form.Birthplace, TranscriptEthnicity=form.Ethnicity,
            Years=form.Years, ComparePresentCertificatesOnly=true,
            HasFamilyCertificate=a, HasMeritCertificate=true,
            FamilyMartyr=a?"Người được ghi công mẫu":"", FamilyReference=a?"BANG-MAU-01":"",
            MeritMartyr="Người được ghi công mẫu", MeritReference="BANG-MAU-01",
            Relatives=[new(){Name=original.Name,Birth=original.Birth,Relationship="Con (mẫu)"}],
            RelationshipReviewed=false, HasIelts=true, IeltsName=a?"NGUYEN MINH ANH":"TRAN NGOC LINH",
            IeltsBirth=original.Birth, IeltsIdentity=form.Identity, IeltsTrf="TRF-MAU-01", IeltsBand=a?6.5m:6m
        };
    }
}

public sealed partial class SqliteWorkspaceStore
{
    private static PracticeCase RequirePracticePack(DbConnection c,DbTransaction t,Applicant applicant)
    {
        if(PracticeProfiles.Identify(applicant) is not PracticeCase sample)
            throw new InvalidOperationException("Chỉ dùng điền nhanh cho phiếu thực hành A hoặc B.");
        var expected=PracticeProfiles.Pictures(sample).ToList();
        const string error="Bộ tệp hiện tại khác bộ ảnh thực hành. Hãy kiểm tra lại tệp và nhập từ chứng từ.";
        using var cmd=Command(c,t,"SELECT kind,filename,mime,content FROM documents WHERE applicant_id=$a AND revision=$r",
            ("$a",applicant.Id),("$r",applicant.Revision));
        using var reader=cmd.ExecuteReader();
        while(reader.Read())
        {
            string kind=reader.GetString(0),name=reader.GetString(1);
            int i=expected.FindIndex(x=>x.Kind==kind && x.Name==name);
            if(i<0 || reader.GetString(2)!="image/png" || !expected[i].Bytes.AsSpan().SequenceEqual((byte[])reader.GetValue(3)))
                throw new InvalidOperationException(error);
            expected.RemoveAt(i);
        }
        if(expected.Count!=0)throw new InvalidOperationException(error);
        return sample;
    }

    internal ExtendedEvidence LoadPracticeEvidence(string officer,string session,long version,string token,string id,int revision)
    {
        using var c=Open();using var t=BeginStore(c);
        var lease=RequireLease(c,t,officer,session,token,reviewClock.GetUtcNow());
        var applicant=RequireApplicant(c,t,version,id);
        if(lease.Hold.ApplicantId!=id || lease.Hold.Revision!=revision || applicant.Revision!=revision || applicant.Status!=FileStatus.Pending)
            throw new InvalidOperationException("Cần nhận đúng phiên bản phiếu trước khi điền mẫu.");
        var sample=RequirePracticePack(c,t,applicant);
        t.Commit();
        return PracticeReview.Transcription(sample);
    }
}
