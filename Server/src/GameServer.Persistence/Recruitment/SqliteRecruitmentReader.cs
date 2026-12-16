using TranKyLoanThe.GameServer.Core;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record RecruitmentCounter(string ConfigRevision,int UsedFree,long LastFree,long LastRecovery,
    int DrawCount,long Revision);

public sealed class SqliteRecruitmentReader(SqliteDatabase database)
{
    public (long Revision,Dictionary<int,RecruitmentCounter> Counters) Read(string account)
    {
        using var db=database.Open();
        using var query=Command(db,null,"""
            SELECT c.revision,r.pool_id,r.config_revision,r.used_free,r.last_free,r.last_recovery,r.draw_count,r.revision
            FROM characters c LEFT JOIN recruitment_counters r ON r.character_id=c.id WHERE c.account_id=$a
            """,("$a",account));
        using var rows=query.ExecuteReader();
        if (!rows.Read()) throw new GameFault(404,"missing_character");
        long revision=rows.GetInt64(0);
        var counters=new Dictionary<int,RecruitmentCounter>();
        do
        {
            if (!rows.IsDBNull(1)) counters.Add(rows.GetInt32(1),new(rows.GetString(2),rows.GetInt32(3),
                rows.GetInt64(4),rows.GetInt64(5),rows.GetInt32(6),rows.GetInt64(7)));
        } while (rows.Read());
        return (revision,counters);
    }
}
