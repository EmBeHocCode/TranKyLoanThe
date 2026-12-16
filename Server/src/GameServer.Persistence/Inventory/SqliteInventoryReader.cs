using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqliteInventoryReader(SqliteDatabase database,TimeProvider? clock=null)
{
    public InventoryView Read(string accountId, bool requireCharacter = false, IEnumerable<int>? checkBags=null)
    {
        using var db = database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        using var query = Command(db, tx, """
            SELECT i.item_template_id,i.quantity,c.revision,c.level,c.id FROM characters c
            LEFT JOIN inventory_stacks i ON i.character_id=c.id WHERE c.account_id=$account
            ORDER BY i.item_template_id
            """, ("$account", accountId));
        using var rows = query.ExecuteReader();
        var items = new List<ItemStack>();
        if (!rows.Read())
        {
            if (requireCharacter) throw new GameFault(404, "missing_character");
            return new InventoryView(items);
        }
        var revision=rows.GetInt64(2);
        var level=rows.GetInt32(3);
        var owner=rows.GetInt64(4);
        do
        {
            if (!rows.IsDBNull(0)) items.Add(new ItemStack(rows.GetInt32(0), rows.GetInt64(1)));
        } while (rows.Read());
        rows.Close();
        var view=new InventoryView(items) { Revision=revision,Level=level,
            ServerTime=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds() };
        using (var lots=Command(db,tx,"""
            SELECT item_template_id,quantity,id,acquired_at,expires_at FROM inventory_lots
            WHERE character_id=$id AND quantity>0 ORDER BY item_template_id,id
            """,("$id",owner)))
        using (var lot=lots.ExecuteReader())
            while (lot.Read()) items.Add(new(lot.GetInt32(0),lot.GetInt64(1),lot.GetInt64(2),lot.GetInt64(3),
                lot.IsDBNull(4) ? null : lot.GetInt64(4)));
        using (var uses=Command(db,tx,"""
            SELECT item_template_id,COUNT(*) FROM item_daily_uses WHERE character_id=$id AND game_day=$day
            GROUP BY item_template_id
            """,("$id",owner),("$day",DirectUseRule.GameDay(view.ServerTime))))
        using (var used=uses.ExecuteReader())
            while (used.Read()) view.DailyUses.Add(used.GetInt32(0),used.GetInt32(1));
        foreach (int bag in checkBags??[])
        {
            try { SqliteAssetRepository.RequireSpace(db,tx,owner,DirectUseRule.Bag(bag),1); }
            catch (GameFault ex) when (ex.Code is "capacity_unverified" or "bag_full") { view.BagBlocks[bag]=ex.Code; }
        }
        tx.Commit();
        return view;
    }

}
