namespace TranKyLoanThe.GameServer.Protocol;

public sealed record WalletView(IReadOnlyDictionary<string, long> Balances);
public sealed record InventoryView(IReadOnlyList<ItemStack> Items)
{
    [System.Text.Json.Serialization.JsonIgnore] public long Revision { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public int Level { get; init; }
}
public sealed record ItemStack(int TemplateId, long Quantity);
public sealed record BagStack(int TemplateId, long Quantity, string Table, int? UseMax=null, bool? Batch=null);
public sealed record ItemBagView(IReadOnlyList<BagStack> Items, int OtherStacks, string ConfigRevision,
    long Revision, string? UseRevision);
public sealed record DirectUseRule(int TemplateId, int MinimumLevel, int? MaximumLevelExclusive,
    bool? LimitUse, string Mode, GrowthPrize[] Rewards)
{
    // BagItemProxy.calcuUseMax applies this ceiling only to non-EXP items.
    public const int Maximum=99999;
    public int Limit(int level,long held) => level<MinimumLevel || level>=MaximumLevelExclusive ? 0 :
        (int)Math.Min(held,LimitUse==true ? 1 : Maximum);
}
public sealed record UseDirectItem(int TemplateId,int Count,long Revision,string ConfigRevision,Guid RequestId);
public sealed record DirectUseResult(long Revision,int TemplateId,int Count,long Remaining);
