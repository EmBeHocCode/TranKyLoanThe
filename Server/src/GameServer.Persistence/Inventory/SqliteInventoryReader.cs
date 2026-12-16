using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqliteInventoryReader(SqliteDatabase database)
{
    public InventoryView Read(string accountId, bool requireCharacter = false)
    {
        using var db = database.Open();
        using var query = Command(db, null, """
            SELECT i.item_template_id,i.quantity,c.revision,c.level FROM characters c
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
        do
        {
            if (!rows.IsDBNull(0)) items.Add(new ItemStack(rows.GetInt32(0), rows.GetInt64(1)));
        } while (rows.Read());
        return new InventoryView(items) { Revision=revision,Level=level };
    }

}
