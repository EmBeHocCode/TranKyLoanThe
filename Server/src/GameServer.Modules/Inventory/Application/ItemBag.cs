using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Inventory;

public sealed class ItemBag(SqliteInventoryReader reader)
{
    public ItemBagView Read(string accountId)
    {
        var inventory = reader.Read(accountId, requireCharacter: true);
        var items = new List<BagStack>();
        foreach (var stack in inventory.Items)
        {
            if (ItemBagCatalog.TableFor(stack.TemplateId) is { } table)
                items.Add(new BagStack(stack.TemplateId, stack.Quantity, table));
        }
        return new ItemBagView(items, inventory.Items.Count - items.Count, ItemBagCatalog.Revision);
    }
}
