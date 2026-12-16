using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record WalletView(IReadOnlyDictionary<string, long> Balances);
public sealed record InventoryView(IReadOnlyList<ItemStack> Items)
{
    [System.Text.Json.Serialization.JsonIgnore] public long Revision { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public int Level { get; init; }
    [JsonIgnore] public Dictionary<int,string> BagBlocks { get; init; } = [];
}
public sealed record ItemStack(int TemplateId, long Quantity);
public sealed record BagStack(int TemplateId, long Quantity, string Table, int? UseMax=null, bool? Batch=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] GrowthPrize[]? Choices=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? UseBagIds=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? UseBlock=null);
public sealed record ItemBagView(IReadOnlyList<BagStack> Items, int OtherStacks, string ConfigRevision,
    long Revision, string? UseRevision);
public sealed record DirectUseRule(int TemplateId, int MinimumLevel, int? MaximumLevelExclusive,
    bool? LimitUse, string Mode, GrowthPrize[] Rewards,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? BagInputLimit=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? SelectMaxNum=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? UseBagIds=null)
{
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
public sealed record UseDirectItem(int TemplateId,int Count,long Revision,string ConfigRevision,Guid RequestId,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? ChoiceIndex=null);
public sealed record DirectUseResult(long Revision,int TemplateId,int Count,long Remaining);
