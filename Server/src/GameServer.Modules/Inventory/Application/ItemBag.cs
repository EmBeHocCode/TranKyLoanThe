using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using TranKyLoanThe.GameServer.Core;

namespace TranKyLoanThe.GameServer.Modules.Inventory;

public sealed class ItemBag(SqliteInventoryReader reader,AssetCatalog? catalog=null)
{
    public ItemBagView Read(string accountId)
    {
        var policy=catalog?.DirectUseWithBoxes();
        var sales=catalog?.ItemSales();
        var inventory=reader.Read(accountId,true,policy?.Rules.Values.SelectMany(r=>r.UseBagIds??[]).Distinct());
        var items = new List<BagStack>();
        foreach (var stack in inventory.Items)
        {
            if (ItemBagCatalog.TableFor(stack.TemplateId) is { } table)
            {
                var rule=policy?.Rules.GetValueOrDefault(stack.TemplateId);
                int used=inventory.DailyUses.GetValueOrDefault(stack.TemplateId);
                // Keep expired lots visible as owned. Expiry comes from the lot
                // itself and is known even when the catalog has no payout rule.
                var block=rule?.TimeBlock(inventory.ServerTime,stack.AcquiredAt,stack.ExpireTime,used)
                    ?? (rule==null && stack.ExpireTime<inventory.ServerTime ? "item_expired" : null)
                    ?? rule?.UseBagIds?.Select(b=>inventory.BagBlocks.GetValueOrDefault(b)).FirstOrDefault(s=>s!=null);
                int? maximum=block==null ? rule?.Limit(inventory.Level,stack.Quantity) : 0;
                // The fixed outfit dialog and the settlement both grant one right.
                // Choice panels still validate the reader's selectable quantity first.
                if (maximum>1 && rule is {Mode:"fixedUnrestricted",WardrobeRevision:not null}) maximum=1;
                items.Add(new BagStack(stack.TemplateId,stack.Quantity,table,
                    maximum,rule==null ? null : rule.LimitUse==false && stack.Quantity>1,
                    rule?.Mode=="choice" ? rule.Rewards : null,rule?.UseBagIds,
                    block,
                    stack.LotId,stack.AcquiredAt,stack.ExpireTime,rule?.DailyLimit,
                    rule?.DailyLimit is int limit ? Math.Max(0,limit-used) : null,rule?.DelayDays,rule?.UnlockAt(stack.AcquiredAt),
                    stack.LotId==null ? sales?.Rules.GetValueOrDefault(stack.TemplateId) : null));
            }
        }
        return new ItemBagView(items, inventory.Items.Count - items.Count, ItemBagCatalog.Revision,inventory.Revision,
            policy?.Revision,inventory.ServerTime,inventory.Level,sales?.Revision,sales?.Limit,
            policy is { Boxes: { } boxes } p ? boxes.Preview(inventory.Items,inventory.Level,p.Rules) : null,
            policy?.Boxes?.Limit);
    }
}

public sealed class AssetInventory(SqliteAssetRepository repository, AssetCatalog catalog, ConfigCatalog? unlocks=null)
{
    // A recipe yielding a delayed item must quote the acquisition policy too.
    private (FragmentCatalog Recipes,HashSet<int> Delayed) Recipes()
    {
        var recipes=catalog.Read();
        if (recipes.Revision==null || !recipes.Rules.Values.Any(r=>r.Kind=="item" &&
            ItemBagCatalog.TableFor(r.TargetId)=="item_direct")) return (recipes,[]);
        var policy=catalog.DirectUse();
        if (policy==null) return (recipes,[]);
        var delayed=recipes.Rules.Values.Where(r=>r.Kind=="item" &&
            policy.Value.Rules.GetValueOrDefault(r.TargetId)?.DelayDays!=null).Select(r=>r.SourceId).ToHashSet();
        if (delayed.Count==0) return (recipes,delayed);
        var revision=Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{recipes.Revision}/{policy.Value.Revision}")));
        return (recipes with {Revision=revision},delayed);
    }

    public DirectUseResult Use(string account,UseDirectItem request)
    {
        if (ItemBagCatalog.TableFor(request.TemplateId)!="item_direct" || request.Count<1 || request.LotId<=0 ||
            (request.ChoiceIndex==null && request.Count>DirectUseRule.Maximum) ||
            request.ConfigRevision?.Length!=64) throw new GameFault(400,"invalid_direct_use");
        var policy=catalog.DirectUse();
        return repository.Use(account,request,policy?.Revision,policy?.Rules);
    }

    public BoxReceipt Open(string account,OpenBoxes request)
    {
        if (request.Stacks is not {Length:>0} || request.ConfigRevision?.Length!=64 ||
            request.Stacks.Any(s=>s is not {TemplateId:>0,Quantity:>0 and <=DirectUseRule.Maximum}) ||
            request.Stacks.Select(s=>s.TemplateId).Distinct().Count()!=request.Stacks.Length)
            throw new GameFault(400,"invalid_boxes");
        return repository.OpenBoxes(account,request,catalog.DirectUseWithBoxes());
    }

    public SaleReceipt Sell(string account,SellItems request)
    {
        if (request.Stacks is not {Length:>0} || request.ConfigRevision?.Length!=64 ||
            request.Stacks.Any(s=>s is not {TemplateId:>0,Quantity:>0}) ||
            request.Stacks.Select(s=>s.TemplateId).Distinct().Count()!=request.Stacks.Length)
            throw new GameFault(400,"invalid_sale");
        // The order of Lua sellMap keys is not deterministic on retry.
        var ordered=request with { Stacks=request.Stacks.OrderBy(t=>t.TemplateId).ToArray() };
        return repository.Sell(account,ordered,catalog.ItemSales());
    }

    public OwnedAssets Read(string accountId)
    {
        var (current,_) = Recipes();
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
        var (current,delayed) = Recipes();
        return repository.Compose(accountId,request,current.Revision,current.Rules.GetValueOrDefault(request.TemplateId),
            delayed.Contains(request.TemplateId));
    }
}
