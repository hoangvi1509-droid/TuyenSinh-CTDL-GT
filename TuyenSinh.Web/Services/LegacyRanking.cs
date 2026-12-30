using System.Data.Common;
using System.Text.Json;
using System.Text.Json.Nodes;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed partial class SqliteWorkspaceStore
{
    // Before the combination merge SQL stored the first three grade-12 cells.
    // Only upgrade that exact layout. Compare both old copies before touching derived columns.
    internal static bool HasLegacyRanking(string snapshot)=>!snapshot.Contains("\"SubjectTotal\":",StringComparison.Ordinal)
        && !snapshot.Contains("\"Applicants\":[]",StringComparison.Ordinal);

    internal static string LegacyDeclaration(Applicant old)
    {
        var node=JsonSerializer.SerializeToNode(Declaration(old))!.AsObject();
        node.Remove("SubjectTotal");node.Remove("PriorityBonus");
        bool complete=true;
        if(old.Registration?.Form2026 is { } form)
        {
            var year=form.Years[2];
            Same(old.Score1==(year.Marks[0]??0) && old.Score2==(year.Marks[1]??0) && old.Score3==(year.Marks[2]??0)
                && old.Registration.School==year.School,"điểm lưu theo công thức lớp 12");
            complete=year.Period==SchoolYear.FullYear && year.Marks.Take(3).All(x=>x.HasValue);
            node["Registration"]!["Form2026"]!["HasRankingScores"]=complete;
        }
        node["HasRankingScores"]=complete;
        node["Total"]=old.SubjectTotal;
        node["RankingTotal"]=complete?old.SubjectTotal:null;
        return node.ToJsonString();
    }

    private static void UpgradeRanking(DbConnection c,DbTransaction t,string raw,AdmissionWorkspace current,bool relational)
    {
        var before=JsonSerializer.Deserialize<WorkspaceSnapshot>(raw)??throw new InvalidDataException("Thiếu bản chụp cũ.");
        if(!before.Applicants.Any())return;
        if(relational)
        {
            foreach(var old in before.Applicants)
            {
                var expected=LegacyDeclaration(old);
                using(var cmd=Command(c,t,"""
                    SELECT name,sample_group,score1,score2,score3,has_ranking_scores,declaration
                    FROM dbo.rel_versions WHERE code=$i AND revision=$r
                    """,("$i",old.Id),("$r",old.Revision)))
                using(var r=cmd.ExecuteReader())
                {
                    using var json=JsonDocument.Parse(expected);
                    Same(r.Read() && r.GetString(0)==old.Name && r.GetString(1)==old.Group &&
                        r.GetDecimal(2)==old.Score1 && r.GetDecimal(3)==old.Score2 && r.GetDecimal(4)==old.Score3 &&
                        r.GetBoolean(5)==json.RootElement.GetProperty("HasRankingScores").GetBoolean() &&
                        EqualJson(r.GetString(6),expected),"phiếu SQL trước chuyển đổi điểm");
                }
                var file=current.Find(old.Id)??throw new InvalidDataException("Thiếu hồ sơ khi đổi điểm.");
                Execute(c,t,"""
                    UPDATE dbo.rel_versions SET sample_group=$g,score1=$a,score2=$b,score3=$d,has_ranking_scores=$h,declaration=$j
                    WHERE code=$i AND revision=$r
                    """,("$g",file.Group),("$a",Precise(file.Score1)),("$b",Precise(file.Score2)),("$d",Precise(file.Score3)),
                    ("$h",file.HasRankingScores),("$j",JsonSerializer.Serialize(Declaration(file))),("$i",file.Id),("$r",file.Revision));
            }
        }
        // ReadWorkspace below verifies the relational form, all academic cells, queue, reviews
        // and audit against this new snapshot before the caller can commit the transaction.
        Execute(c,t,"UPDATE workspace SET snapshot=$j WHERE id=1",("$j",current.SnapshotJson()));
    }
}
