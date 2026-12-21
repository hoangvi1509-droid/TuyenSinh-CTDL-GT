using System.Data.Common;
using System.Text.Json;
using TuyenSinh.Core;

namespace TuyenSinh.Web.Services;

public sealed partial class SqliteWorkspaceStore
{
    // Used only when the caller has already selected reset and all declarations are simple synthetic rows.
    // Inserts obey the same constraints, transaction, version and shadow verification as the ordinary path.
    private static void WriteSimpleBatch(DbConnection c,DbTransaction t,AdmissionWorkspace ws,List<Applicant> files)
    {
        const int block=1000;
        int ordinal=0;
        foreach(var slice in files.Chunk(block))
        {
            var payload=slice.Select(a=>new {code=a.Id,rev=a.Revision,student=a.Name,grp=a.Group,
                m1=Precise(a.Score1),m2=Precise(a.Score2),m3=Precise(a.Score3),decl=Declaration(a),
                idx=++ordinal,stateId=(int)a.Status,docs=a.HasDocuments});
            Execute(c,t,"""
                INSERT INTO dbo.rel_versions(code,revision,name,sample_group,score1,score2,score3,has_ranking_scores,declaration)
                SELECT code,rev,student,grp,m1,m2,m3,1,decl FROM OPENJSON($payload)
                WITH(code nvarchar(64),rev int,student nvarchar(100),grp nvarchar(64),m1 decimal(18,8),
                     m2 decimal(18,8),m3 decimal(18,8),decl nvarchar(max) AS JSON);
                INSERT INTO dbo.rel_current(code,revision,ordinal,state,has_documents,evidence,check_json)
                SELECT code,rev,idx,stateId,docs,NULL,NULL FROM OPENJSON($payload)
                WITH(code nvarchar(64),rev int,idx int,stateId int,docs bit);
                """,("$payload",JsonSerializer.Serialize(payload)));
        }
        long position=0;
        foreach(var slice in ws.Pending().Chunk(block))
        {
            var rows=slice.Select(id=>new {idx=++position,code=id,rev=ws.Find(id)!.Revision});
            Execute(c,t,"""
                INSERT INTO dbo.rel_fifo(position,code,revision)
                SELECT idx,code,rev FROM OPENJSON($payload) WITH(idx bigint,code nvarchar(64),rev int)
                """,("$payload",JsonSerializer.Serialize(rows)));
        }
        foreach(var slice in ws.Logs().Chunk(block))
        {
            var rows=slice.Select(x=>new {seq=x.Sequence,code=x.Id,stamp=x.Time.ToString("O"),msg=x.Action});
            Execute(c,t,"""
                INSERT INTO dbo.rel_audit([sequence],code,occurred_at,action)
                SELECT seq,code,stamp,msg FROM OPENJSON($payload)
                WITH(seq bigint,code nvarchar(64),stamp nvarchar(40),msg nvarchar(max))
                """,("$payload",JsonSerializer.Serialize(rows)));
        }
    }
}
