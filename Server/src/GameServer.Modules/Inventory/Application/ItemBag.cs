using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using TranKyLoanThe.GameServer.Core;

namespace TranKyLoanThe.GameServer.Modules.Inventory;

public sealed class ItemBag(SqliteInventoryReader reader,AssetCatalog? catalog=null)
{
    public ItemBagView Read(string accountId)
    {
        var policy=catalog?.DirectUse();
        var inventory=reader.Read(accountId,true,policy?.Rules.Values.SelectMany(r=>r.UseBagIds??[]).Distinct());
        var items = new List<BagStack>();
        foreach (var stack in inventory.Items)
        {
            if (ItemBagCatalog.TableFor(stack.TemplateId) is { } table)
            {
                var rule=policy?.Rules.GetValueOrDefault(stack.TemplateId);
                items.Add(new BagStack(stack.TemplateId,stack.Quantity,table,
                    rule?.Limit(inventory.Level,stack.Quantity),rule==null ? null : rule.LimitUse==false && stack.Quantity>1,
                    rule?.Mode=="choice" ? rule.Rewards : null,rule?.UseBagIds,
                    rule?.UseBagIds?.Select(b=>inventory.BagBlocks.GetValueOrDefault(b)).FirstOrDefault(s=>s!=null)));
            }
        }
        return new ItemBagView(items, inventory.Items.Count - items.Count, ItemBagCatalog.Revision,inventory.Revision,policy?.Revision);
    }
}

public sealed class AssetInventory(SqliteAssetRepository repository, AssetCatalog catalog, ConfigCatalog? unlocks=null)
{
    public DirectUseResult Use(string account,UseDirectItem request)
    {
        if (ItemBagCatalog.TableFor(request.TemplateId)!="item_direct" || request.Count<1 ||
            (request.ChoiceIndex==null && request.Count>DirectUseRule.Maximum) ||
            request.ConfigRevision?.Length!=64) throw new GameFault(400,"invalid_direct_use");
        var policy=catalog.DirectUse();
        return repository.Use(account,request,policy?.Revision,policy?.Rules.GetValueOrDefault(request.TemplateId));
    }

    public OwnedAssets Read(string accountId)
    {
        var current = catalog.Read();
        var view = repository.Read(accountId,current.Revision,current.Rules,catalog.Bags());
        var gear = catalog.Equipment();
        var arms = catalog.Attributes()?.Rules.Arms;
        var gate = unlocks?.FindUnlock(3);
        var refine = unlocks?.FindUnlock(22);
        return view with {
            RefinementUnlock = refine is { RequiredStage:null, RequiredVip:null, RequiredLevel:>0 } ? refine.RequiredLevel : null,
            EquipmentLevel = gate is { RequiredStage:null, RequiredVip:null } ? gate.RequiredLevel : null,
            Equipment = view.Equipment.Select(entry => gear.Types.TryGetValue(entry.TemplateId,out int type)
                ? entry with { EquipType=type,
                    BaseAttributes=arms?.GetValueOrDefault(entry.TemplateId)?.AtLevel(entry.Level) } : entry).ToArray()
        };
    }

    public ExpansionResult Expand(string accountId, ExpandBag request)
    {
        if (request.Bag is not ("hero" or "equipment") || request.Purchases < 0 ||
            request.PolicyRevision?.Length!=64)
            throw new GameFault(400,"invalid_bag_expansion");
        return repository.Expand(accountId,request,catalog.Bags());
    }

    public CompositionResult Compose(string accountId, ComposeFragments request)
    {
        if (request.TemplateId <= 0 || request.Count is < 1 or > ComposeFragments.Maximum || request.ConfigRevision?.Length != 64)
            throw new GameFault(400,"invalid_composition");
        var current = catalog.Read();
        return repository.Compose(accountId,request,current.Revision,current.Rules.GetValueOrDefault(request.TemplateId));
    }
}
