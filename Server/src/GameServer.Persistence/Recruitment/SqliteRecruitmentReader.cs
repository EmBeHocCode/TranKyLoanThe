using TranKyLoanThe.GameServer.Core;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record RecruitmentCounter(string ConfigRevision,int UsedFree,long LastFree,long LastRecovery,
    int DrawCount,long Revision);

public sealed class SqliteRecruitmentReader(SqliteDatabase database)
{
    public (long Revision,Dictionary<int,RecruitmentCounter> Counters,Dictionary<int,decimal> Owned)
        Read(string account,IEnumerable<int> materials)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        using var query=Command(db,tx,"""
            SELECT c.revision,r.pool_id,r.config_revision,r.used_free,r.last_free,r.last_recovery,r.draw_count,r.revision,c.id
            FROM characters c LEFT JOIN recruitment_counters r ON r.character_id=c.id WHERE c.account_id=$a
            """,("$a",account));
        using var rows=query.ExecuteReader();
        if (!rows.Read()) throw new GameFault(404,"missing_character");
        long revision=rows.GetInt64(0);
        long owner=rows.GetInt64(8);
        var counters=new Dictionary<int,RecruitmentCounter>();
        do
        {
            if (!rows.IsDBNull(1)) counters.Add(rows.GetInt32(1),new(rows.GetString(2),rows.GetInt32(3),
                rows.GetInt64(4),rows.GetInt64(5),rows.GetInt32(6),rows.GetInt64(7)));
        } while (rows.Read());
        rows.Close();
        // Match the bag display, including lots. Never use this total for billing.
        var owned=new Dictionary<int,decimal>();
        foreach (int item in materials.Distinct())
        {
            using var stock=Command(db,tx,"""
                SELECT quantity FROM inventory_stacks WHERE character_id=$c AND item_template_id=$i
                UNION ALL
                SELECT quantity FROM inventory_lots WHERE character_id=$c AND item_template_id=$i AND quantity>0
                """,("$c",owner),("$i",item));
            using var counts=stock.ExecuteReader();
            decimal total=0;
            while(counts.Read()) total+=counts.GetInt64(0);
            owned.Add(item,total);
        }
        tx.Commit();
        return (revision,counters,owned);
    }
}
