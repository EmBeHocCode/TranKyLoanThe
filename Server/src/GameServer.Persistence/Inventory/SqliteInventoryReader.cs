using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqliteInventoryReader(SqliteDatabase database)
{
    public InventoryView Read(string accountId)
    {
        using var db = database.Open();
        using var query = Command(db, null, """
            SELECT i.item_template_id,i.quantity FROM characters c
            JOIN inventory_stacks i ON i.character_id=c.id WHERE c.account_id=$account
            ORDER BY i.item_template_id
            """, ("$account", accountId));
        using var rows = query.ExecuteReader();
        var items = new List<ItemStack>();
        while (rows.Read()) items.Add(new ItemStack(rows.GetInt32(0), rows.GetInt64(1)));
        return new InventoryView(items);
    }

}
