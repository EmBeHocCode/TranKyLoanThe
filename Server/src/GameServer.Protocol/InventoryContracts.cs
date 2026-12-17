using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record WalletView(IReadOnlyDictionary<string, long> Balances);
// Static reader facts only. No player-specific price, quota or availability.
public sealed record ExecutionShopInfo(int ShopId,int WareId,int TemplateId,int Quantity,
    int CurrencyType,int BaseGold,int MinimumLevel,string Revision)
{
    public bool PurchaseSupported => false;
}
public sealed record InventoryView(IReadOnlyList<ItemStack> Items)
{
    [System.Text.Json.Serialization.JsonIgnore] public long Revision { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public int Level { get; init; }
    [JsonIgnore] public Dictionary<int,string> BagBlocks { get; init; } = [];
    [JsonIgnore] public Dictionary<int,int> DailyUses { get; init; } = [];
    [JsonIgnore] public long ServerTime { get; init; }
}
public sealed record ItemStack(int TemplateId, long Quantity,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? LotId=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? AcquiredAt=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? ExpireTime=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool TrackAcquisition=false);
public sealed record BagStack(int TemplateId, long Quantity, string Table, int? UseMax=null, bool? Batch=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] GrowthPrize[]? Choices=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? UseBagIds=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? UseBlock=null,
    long? LotId=null,long? AcquiredAt=null,long? ExpireTime=null,int? DailyLimit=null,int? DailyRemaining=null,
    int? DelayDays=null,long? UnlockAt=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] ItemSaleRule? Sale=null);
public sealed record ItemBagView(IReadOnlyList<BagStack> Items, int OtherStacks, string ConfigRevision,
    long Revision, string? UseRevision,long ServerTime=0,int Level=0,
    string? SaleRevision=null,int? SaleLimit=null,StackSelection[]? BoxPreview=null,int? BoxLimit=null);
public sealed record ItemSaleRule(int TemplateId,int Sell,int CurrencyType,int UnitPrice);
public sealed record ItemSalePolicy(int Limit,ItemSaleRule[] Items);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StackSelection(int TemplateId,long Quantity);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SellItems(StackSelection[] Stacks,long Revision,string ConfigRevision,Guid RequestId);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OpenBoxes(StackSelection[] Stacks,long Revision,string ConfigRevision,Guid RequestId);
public sealed record BoxReceipt(long Revision, int Stacks, long Opened);
public sealed record BoxPolicy(int Limit,int[] TemplateIds)
{
    // Keep the same order as the bag reader. Never include lots or partially open a stack.
    public StackSelection[] Preview(IEnumerable<ItemStack> items,int level,IReadOnlyDictionary<int,DirectUseRule> rules)
    {
        var allowed=TemplateIds.ToHashSet();
        return items.Where(s=>s.LotId==null && s.Quantity>0 && allowed.Contains(s.TemplateId) &&
            rules.GetValueOrDefault(s.TemplateId) is {Mode:"fixedUnrestricted",LimitUse:false,
                DailyLimit:null,DelayDays:null} rule && rule.Limit(level,s.Quantity)==s.Quantity)
            .OrderBy(s=>s.TemplateId).Take(Limit).Select(s=>new StackSelection(s.TemplateId,s.Quantity)).ToArray();
    }
}
public sealed record SaleReceipt(long Revision,int Stacks,string Currency,long Amount);
public sealed record DirectUseRule(int TemplateId, int MinimumLevel, int? MaximumLevelExclusive,
    bool? LimitUse, string Mode, GrowthPrize[] Rewards,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? BagInputLimit=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? SelectMaxNum=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? UseBagIds=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? DailyLimit=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? DelayDays=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? CampaignChapters=null)
{
    // Bound by the importer, never supplied by the player or a content author.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? WardrobeRevision { get; init; }

    public long? UnlockAt(long? acquired) => acquired is long t && DelayDays is int days
        ? GameCalendar.Boundary(t,days) : null;
    public string? TimeBlock(long now,long? acquired,long? expires,int used)
    {
        if (expires<now) return "item_expired";
        if (DelayDays!=null && acquired==null) return "item_time_unverified";
        if (now<UnlockAt(acquired)) return "item_delayed";
        if (used>=DailyLimit) return "item_daily_limit";
        return null;
    }
    public static string Bag(int id) => id switch { 1=>"hero",2=>"equipment",_=>throw new InvalidDataException("Unknown bag.") };
    // BagItemProxy.calcuUseMax applies this ceiling only to non-EXP items.
    public const int Maximum=99999;
    public int Limit(int level,long held)
    {
        if (level<MinimumLevel || level>=MaximumLevelExclusive) return 0;
        // BagItemChoosePanel caps the box count, not the number of selections.
        int cap=Mode=="choice" ? Math.Min(BagInputLimit??0,SelectMaxNum??int.MaxValue)
            : LimitUse==true ? 1 : Maximum;
        return (int)Math.Min(held,cap);
    }
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UseDirectItem(int TemplateId,int Count,long Revision,string ConfigRevision,Guid RequestId,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? ChoiceIndex=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? LotId=null);
public sealed record DirectUseResult(long Revision,int TemplateId,int Count,long Remaining);
