using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record FragmentRule(int SourceId, string Kind, int TargetId, int? Required, int? PrototypeId,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? InitialLevel=null);
public sealed record FragmentStack(int TemplateId, long Quantity, string Kind, int TargetId, int? Required, bool Ready)
{
    public bool OnFormation { get; init; }
    // The baseline displays the full quotient but caps the quantity selector.
    // A string keeps large inventories exact through Android JSON and LuaJIT.
    [JsonNumberHandling(JsonNumberHandling.WriteAsString)]
    public long? Sets => Required is > 0 ? Quantity / Required.Value : null;
    public int? FreeSlots { get; init; }
}
public sealed record EquipmentEntry(long Id, int TemplateId, int? Level, long? HeroId, int? Position, long Revision)
{
    public int? EquipType { get; init; }
    public int RefinementLevel { get; init; }
    [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public long RefinementTotalExp { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<int,double>? BaseAttributes { get; init; }
}
public sealed record OwnedAssets(long Revision, string? ConfigRevision, IReadOnlyList<FragmentStack> Fragments,
    IReadOnlyList<EquipmentEntry> Equipment, int? HeroCapacity, int? EquipmentCapacity)
{
    public int? EquipmentLevel { get; init; }
    public int? RefinementUnlock { get; init; }
    public IReadOnlyList<BagQuote> BagQuotes { get; init; } = [];
}
public sealed record ComposeFragments(int TemplateId, int Count, long Revision, string? ConfigRevision, Guid RequestId)
{
    public const int Maximum = 99999; // BagFragmentCompose.USEMAX
}
public sealed record CompositionResult(long Revision, int SourceId, long Spent, string Kind, int TargetId,
    int Count, IReadOnlyList<long> InstanceIds);
public sealed record RemoveFromFormation(int Slot, long HeroId, long Revision, Guid RequestId);
public sealed record RemovalResult(long Revision, int Slot, long HeroId);
public sealed record EquipmentRule(int TemplateId, int Type, int? IfExp, int? IfNotEquip);
public sealed record ChangeEquipment(long EquipmentId, long HeroId, int Slot, long Revision,
    long EquipmentRevision, bool? Equip, Guid RequestId)
{
    // Keep the persisted JSON fingerprint of pre-transfer requests byte-compatible.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? FromSlot { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public long? ReplaceId { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public long? ReplaceRevision { get; init; }
}
public sealed record EquipmentResult(long Revision, long EquipmentId, long EquipmentRevision,
    long? HeroId, int? Position)
{
    public long? ReturnedId { get; init; }
}
public sealed record LevelInputs(int CharacterLevel, int TemplateId, bool IsMain, int Level, long TotalExp,
    IReadOnlyDictionary<int,long> Quantities, long Revision=0)
{
    public IReadOnlyDictionary<int,decimal>? LotQuantities { get; init; }
}
public sealed record LevelPayment(int TemplateId, int Level, int? CurrentExp, string Mode, int TargetLevel,
    bool? ItemsOnly, SortedDictionary<int,int> ItemCost,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? GrantedExp=null)
{
    // Optional reviewed substitutions, in billing order. Not exported by the reader.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<int,int>[]? AlternativeCosts { get; init; }
}
public sealed record LevelOffer(string Mode, int TargetLevel, long TotalExp, SortedDictionary<int,int> ItemCost,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? GrantedExp=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? CostIndex=null);
public sealed record LevelHero(long HeroId, string Mode, long Revision, string ConfigRevision, Guid RequestId,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? CostIndex=null);
public sealed record LevelResult(long Revision, long HeroId, int OldLevel, int NewLevel, long Exp,
    SortedDictionary<int,int> ItemCost,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? GrantedExp=null);
public sealed record LevelMaterial(int TemplateId, string Table, int UnitExp,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Quantity)
{
    [JsonNumberHandling(JsonNumberHandling.WriteAsString)]
    public decimal Owned { get; init; } = Quantity;
}
public sealed record LevelCheck(int Level, int Limit, long? ExpNeeded, decimal? ExpHeld, bool Eligible, string? Reason)
{
    [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public long HeroId { get; init; }
    public int TemplateId { get; init; }
    public long? CurrentExp { get; init; }
    public int? LevelExp { get; init; }
    public IReadOnlyList<LevelMaterial> Materials { get; init; } = [];
    [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public long Revision { get; init; }
    public string? ConfigRevision { get; init; }
    public IReadOnlyList<LevelOffer> Offers { get; init; } = [];
}
