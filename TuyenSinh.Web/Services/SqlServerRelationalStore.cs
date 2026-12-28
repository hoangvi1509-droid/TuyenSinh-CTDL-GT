using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed partial class SqliteWorkspaceStore
{
    private static object DbJson<T>(T? value) where T:class => value is null?DBNull.Value:JsonSerializer.Serialize(value);
    private static Applicant Declaration(Applicant a)=>a with {Status=FileStatus.Pending,HasDocuments=a.Registration is null&&a.HasDocuments,Evidence=null,Check=null};
    private static decimal Precise(decimal value)
    {if(decimal.Round(value,8)!=value)throw new InvalidOperationException("SQL demo chỉ lưu điểm tối đa 8 chữ số thập phân.");return value;}
    // SQL decimal(18,8) pads every mark with zeroes. Keep all significant digits
    // when displaying a reopened form and when building comparison text.
    private static decimal ReadScore(DbDataReader reader,int index)
    {
        decimal value=Precise(reader.GetDecimal(index));
        return decimal.Parse(value.ToString("0.########",CultureInfo.InvariantCulture),CultureInfo.InvariantCulture);
    }
    private static bool EqualJson(string left,string right)
    {
        using var a=JsonDocument.Parse(left);using var b=JsonDocument.Parse(right);
        return Equal(a.RootElement,b.RootElement);
        static bool Equal(JsonElement x,JsonElement y)
        {
            if(x.ValueKind!=y.ValueKind)return false;
            return x.ValueKind switch
            {
                JsonValueKind.Object=>x.EnumerateObject().Count()==y.EnumerateObject().Count() &&
                    x.EnumerateObject().All(p=>y.TryGetProperty(p.Name,out var v)&&Equal(p.Value,v)),
                JsonValueKind.Array=>x.GetArrayLength()==y.GetArrayLength() &&
                    x.EnumerateArray().Zip(y.EnumerateArray()).All(p=>Equal(p.First,p.Second)),
                JsonValueKind.Number=>x.GetDecimal()==y.GetDecimal(),
                JsonValueKind.String=>x.GetString()==y.GetString(),
                _=>true
            };
        }
    }
    private static void Same(bool ok,string what)
    {if(!ok)throw new InvalidDataException("Kho SQL quan hệ không khớp: "+what);}
    private static void WriteFiles(DbConnection c,DbTransaction t,AdmissionWorkspace ws,List<Applicant> files)
    {
        int ordinal=0;
        foreach(var a in files)
        {
            var declaration=JsonSerializer.Serialize(Declaration(a));
            string? existing;
            using(var read=Command(c,t,"SELECT declaration FROM dbo.rel_versions WHERE code=$c AND revision=$r",("$c",a.Id),("$r",a.Revision)))
                existing=read.ExecuteScalar() as string;
            if(existing is null)
            {
                Execute(c,t,"""
                    INSERT INTO dbo.rel_versions(code,revision,name,sample_group,score1,score2,score3,has_ranking_scores,declaration)
                    VALUES($c,$r,$n,$g,$s1,$s2,$s3,$rank,$j)
                    """,("$c",a.Id),("$r",a.Revision),("$n",a.Name),("$g",a.Group),("$s1",Precise(a.Score1)),("$s2",Precise(a.Score2)),("$s3",Precise(a.Score3)),("$rank",a.HasRankingScores),("$j",declaration));
                if(a.Registration?.Form2026 is Exam2026 f)
                {
                    for(int i=0;i<3;i++)
                    {
                        var y=f.Years[i];int grade=i+10;
                        Execute(c,t,"""
                            INSERT INTO dbo.rel_academic_years(code,revision,grade,school,school_code,region,province_code,period,academic,conduct,hk1_academic,hk1_conduct)
                            VALUES($c,$r,$g,$s,$sc,$rg,$pc,$p,$a,$co,$ha,$hc)
                            """,("$c",a.Id),("$r",a.Revision),("$g",grade),("$s",y.School),("$sc",y.SchoolCode),("$rg",y.Region),("$pc",y.ProvinceCode),("$p",y.Period),("$a",y.Academic),("$co",y.Conduct),("$ha",y.Term1Academic),("$hc",y.Term1Conduct));
                        var terms=new[]{y.Marks,y.Term1Marks,y.Term2Marks,y.ReassessmentMarks};
                        // One set-based insert per year, preserving explicit NULL score cells.
                        var scores=new List<object>();
                        for(int term=0;term<4;term++)for(int j=0;j<10;j++)
                            scores.Add(new { term, subject=j+1, score=terms[term][j] is decimal d?(decimal?)Precise(d):null });
                        Execute(c,t,"""
                            INSERT INTO dbo.rel_academic_scores(code,revision,grade,term,subject_id,score)
                            SELECT $c,$r,$g,term,subject,score FROM OPENJSON($json)
                            WITH(term int '$.term',subject int '$.subject',score decimal(18,8) '$.score')
                            """,("$c",a.Id),("$r",a.Revision),("$g",grade),("$json",JsonSerializer.Serialize(scores)));
                    }
                }
            }
            else Same(EqualJson(existing,declaration),"sửa nội dung revision cũ");
            Execute(c,t,"""
                INSERT INTO dbo.rel_current(code,revision,ordinal,state,has_documents,evidence,check_json)
                VALUES($c,$r,$o,$s,$h,$e,$j)
                """,("$c",a.Id),("$r",a.Revision),("$o",++ordinal),("$s",(int)a.Status),("$h",a.HasDocuments),("$e",DbJson(a.Evidence)),("$j",DbJson(a.Check)));
        }
        long position=0;
        foreach(var id in ws.Pending())
            Execute(c,t,"INSERT INTO dbo.rel_fifo(position,code,revision) VALUES($p,$c,$r)",("$p",++position),("$c",id),("$r",ws.Find(id)!.Revision));
        foreach(var entry in ws.Logs())
            Execute(c,t,"INSERT INTO dbo.rel_audit([sequence],code,occurred_at,action) VALUES($s,$c,$t,$a)",("$s",entry.Sequence),("$c",entry.Id),("$t",entry.Time.ToString("O")),("$a",entry.Action));
    }
    private static void WriteRelational(DbConnection c,DbTransaction t,AdmissionWorkspace ws,bool reset)
    {
        // Replace current views from validated Core, preserving historical declarations.
        // Explicit reset is the sole operation that erases historical declarations.
        Execute(c,t,"DELETE FROM dbo.rel_review_items; DELETE FROM dbo.rel_reviews; DELETE FROM dbo.rel_audit; DELETE FROM dbo.rel_fifo; DELETE FROM dbo.rel_current;");
        if(reset)Execute(c,t,"DELETE FROM dbo.rel_academic_scores; DELETE FROM dbo.rel_academic_years; DELETE FROM dbo.rel_versions;");
        var files=ws.All();
        if(reset && files.Count>=10000 && files.All(a=>a.Registration is null))
            WriteSimpleBatch(c,t,ws,files);
        else
            WriteFiles(c,t,ws,files);
        foreach(var round in ws.ReviewHistory())
        {
            Execute(c,t,"INSERT INTO dbo.rel_reviews([sequence],code,revision,occurred_at,outcome,note) VALUES($s,$c,$r,$t,$o,$n)",
                ("$s",round.Sequence),("$c",round.ApplicantId),("$r",round.Revision),("$t",round.Time.ToString("O")),("$o",(int)round.Outcome),("$n",round.Note));
            int itemNo=0;
            foreach(var item in round.Items)
                Execute(c,t,"INSERT INTO dbo.rel_review_items([sequence],ordinal,field,declared,evidence,matches) VALUES($s,$o,$f,$d,$e,$m)",
                    ("$s",round.Sequence),("$o",++itemNo),("$f",item.Field),("$d",item.Declared),("$e",item.Evidence),("$m",item.Matches));
        }
        _=ReadRelational(c,t,ws.SnapshotJson());
    }
    private static AdmissionWorkspace ReadRelational(DbConnection c,DbTransaction t,string shadow)
    {
        var apps=new List<Applicant>();
        using(var cmd=Command(c,t,"""
            SELECT v.code,v.revision,v.name,v.sample_group,v.score1,v.score2,v.score3,v.has_ranking_scores,
                v.declaration,a.state,a.has_documents,a.evidence,a.check_json,a.ordinal
            FROM dbo.rel_current a JOIN dbo.rel_versions v ON a.code=v.code AND a.revision=v.revision ORDER BY a.ordinal
            """))
        using(var r=cmd.ExecuteReader())
        {
            while(r.Read())
            {
                var d=JsonSerializer.Deserialize<Applicant>(r.GetString(8))??throw new InvalidDataException("Phiếu SQL rỗng.");
                Same(d.Id==r.GetString(0)&&d.Revision==r.GetInt32(1)&&d.Name==r.GetString(2)&&d.Group==r.GetString(3)&&
                    d.Score1==r.GetDecimal(4)&&d.Score2==r.GetDecimal(5)&&d.Score3==r.GetDecimal(6)&&r.GetInt32(13)==apps.Count+1,"phiếu khai và chỉ mục");
                apps.Add(d with {Name=r.GetString(2),Group=r.GetString(3),Score1=ReadScore(r,4),Score2=ReadScore(r,5),Score3=ReadScore(r,6),
                    Status=(FileStatus)r.GetInt32(9),HasDocuments=r.GetBoolean(10),
                    Evidence=r.IsDBNull(11)?null:JsonSerializer.Deserialize<ReviewDocuments>(r.GetString(11)),
                    Check=r.IsDBNull(12)?null:JsonSerializer.Deserialize<DocumentCheck>(r.GetString(12))});
            }
        }
        using(var cmd=Command(c,t,"SELECT subject_id,name FROM dbo.rel_subjects ORDER BY subject_id"))
        using(var r=cmd.ExecuteReader())
        {
            int i=0;while(r.Read()){Same(i<Exam2026.Subjects.Length && r.GetInt32(0)==i+1 && r.GetString(1)==Exam2026.Subjects[i],"danh mục môn");i++;}
            Same(i==Exam2026.Subjects.Length,"thiếu môn");
        }
        // Bounded round trips: read all current school years/marks in two ordered result sets.
        // The ordinal is already validated above, so arrays are sufficient for this persistence step.
        var yearsByApp=new List<SchoolYear>[apps.Count];
        var cellCounts=new int[apps.Count];
        for(int i=0;i<apps.Count;i++)yearsByApp[i]=new();
        using(var cmd=Command(c,t,"""
            SELECT a.ordinal,y.grade,y.school,y.school_code,y.region,y.province_code,y.period,y.academic,y.conduct,y.hk1_academic,y.hk1_conduct
            FROM dbo.rel_current a JOIN dbo.rel_academic_years y ON a.code=y.code AND a.revision=y.revision
            ORDER BY a.ordinal,y.grade
            """))
        using(var r=cmd.ExecuteReader())while(r.Read())
        {
            int i=r.GetInt32(0)-1;Same(i>=0&&i<apps.Count,"ordinal lớp");
            var years=yearsByApp[i];Same(r.GetInt32(1)==years.Count+10 && years.Count<3,"thứ tự lớp");
            years.Add(new(){School=r.GetString(2),SchoolCode=r.GetString(3),Region=r.GetString(4),ProvinceCode=r.GetString(5),
                Period=r.GetString(6),Academic=r.GetString(7),Conduct=r.GetString(8),Term1Academic=r.GetString(9),Term1Conduct=r.GetString(10)});
        }
        using(var cmd=Command(c,t,"""
            SELECT a.ordinal,s.grade,s.term,s.subject_id,s.score
            FROM dbo.rel_current a JOIN dbo.rel_academic_scores s ON a.code=s.code AND a.revision=s.revision
            ORDER BY a.ordinal,s.grade,s.term,s.subject_id
            """))
        using(var r=cmd.ExecuteReader())while(r.Read())
        {
            int i=r.GetInt32(0)-1;Same(i>=0&&i<apps.Count,"ordinal điểm");
            int grade=r.GetInt32(1)-10,term=r.GetInt32(2),subject=r.GetInt32(3)-1,cells=cellCounts[i];
            var years=yearsByApp[i];
            Same(grade==cells/40 && term==(cells%40)/10 && subject==cells%10 && grade<years.Count,"ô điểm");
            var y=years[grade];var marks=term switch{0=>y.Marks,1=>y.Term1Marks,2=>y.Term2Marks,_=>y.ReassessmentMarks};
            marks[subject]=r.IsDBNull(4)?null:ReadScore(r,4);cellCounts[i]++;
        }
        for(int i=0;i<apps.Count;i++)
        {
            var f=apps[i].Registration?.Form2026;var years=yearsByApp[i];
            Same(years.Count==(f is null?0:3) && cellCounts[i]==years.Count*40,"số lớp/ô điểm");
            if(f is not null)
            {
                Same(EqualJson(JsonSerializer.Serialize(f.Years),JsonSerializer.Serialize(years)),"học bạ và phiếu revision");
                f.Years=years.ToArray();
            }
        }
        var pending=new List<string>();var audit=new List<AuditEntry>();var reviews=new List<ReviewRound>();
        using(var cmd=Command(c,t,"SELECT position,code FROM dbo.rel_fifo ORDER BY position"))
        using(var r=cmd.ExecuteReader())while(r.Read()){Same(r.GetInt64(0)==pending.Count+1L,"FIFO liên tục");pending.Add(r.GetString(1));}
        using(var cmd=Command(c,t,"SELECT [sequence],occurred_at,code,action FROM dbo.rel_audit ORDER BY [sequence]"))
        using(var r=cmd.ExecuteReader())while(r.Read())audit.Add(new(r.GetInt64(0),ParseTime(r.GetString(1)),r.GetString(2),r.GetString(3)));
        // Read all rounds first; no nested active data readers required.
        var headers=new List<(long Seq,DateTimeOffset Time,string Code,int Revision,FileStatus Outcome,string Note)>();
        using(var cmd=Command(c,t,"SELECT [sequence],occurred_at,code,revision,outcome,note FROM dbo.rel_reviews ORDER BY [sequence]"))
        using(var r=cmd.ExecuteReader())while(r.Read())headers.Add((r.GetInt64(0),ParseTime(r.GetString(1)),r.GetString(2),r.GetInt32(3),(FileStatus)r.GetInt32(4),r.GetString(5)));
        var itemsByRound=new List<CheckItem>[headers.Count];
        for(int i=0;i<headers.Count;i++)itemsByRound[i]=new();
        int index=0;
        using(var cmd=Command(c,t,"SELECT [sequence],ordinal,field,declared,evidence,matches FROM dbo.rel_review_items ORDER BY [sequence],ordinal"))
        using(var r=cmd.ExecuteReader())while(r.Read())
        {
            long seq=r.GetInt64(0);
            while(index<headers.Count&&headers[index].Seq<seq)index++;
            Same(index<headers.Count&&headers[index].Seq==seq,"lượt đối chiếu");
            var items=itemsByRound[index];Same(r.GetInt32(1)==items.Count+1,"thứ tự đối chiếu");
            items.Add(new(r.GetString(2),r.GetString(3),r.GetString(4),r.GetBoolean(5)));
        }
        for(int i=0;i<headers.Count;i++)
        {
            var h=headers[i];reviews.Add(new(h.Seq,h.Time,h.Code,h.Revision,h.Outcome,h.Note,itemsByRound[i].ToArray()));
        }
        var ws=AdmissionWorkspace.Restore(JsonSerializer.Serialize(new WorkspaceSnapshot(1,apps,pending.ToArray(),audit,reviews)));
        // Restore recomputes combination scores, so rows saved before the per-combination formula still open.
        // Both copies go through the same rules; any other difference is still rejected.
        Same(EqualJson(ws.SnapshotJson(),AdmissionWorkspace.Restore(shadow).SnapshotJson()),"bản chụp đối chứng");
        return ws;
    }
    private static DateTimeOffset ParseTime(string value)=>DateTimeOffset.Parse(value,CultureInfo.InvariantCulture);
}
