using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using TranKyLoanThe.GameServer.Core;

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

public sealed class AssetInventory(SqliteAssetRepository repository, AssetCatalog catalog)
{
    public OwnedAssets Read(string accountId)
    {
        var current = catalog.Read();
        return repository.Read(accountId,current.Revision,current.Rules);
    }

    public CompositionResult Compose(string accountId, ComposeFragments request)
    {
        if (request.TemplateId <= 0 || request.Count is < 1 or > ComposeFragments.Maximum || request.ConfigRevision?.Length != 64)
            throw new GameFault(400,"invalid_composition");
        var current = catalog.Read();
        return repository.Compose(accountId,request,current.Revision,current.Rules.GetValueOrDefault(request.TemplateId));
    }
}
