using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record FragmentRule(int SourceId, string Kind, int TargetId, int? Required, int? PrototypeId);
public sealed record FragmentStack(int TemplateId, long Quantity, string Kind, int TargetId, int? Required, bool Ready)
{
    public bool OnFormation { get; init; }
}
public sealed record EquipmentEntry(long Id, int TemplateId, int? Level, long? HeroId, int? Position, long Revision)
{
    public int? EquipType { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<int,double>? BaseAttributes { get; init; }
}
public sealed record OwnedAssets(long Revision, string? ConfigRevision, IReadOnlyList<FragmentStack> Fragments,
    IReadOnlyList<EquipmentEntry> Equipment, int? HeroCapacity, int? EquipmentCapacity)
{
    public int? EquipmentLevel { get; init; }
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
    IReadOnlyDictionary<int,long> Quantities);
public sealed record LevelMaterial(int TemplateId, string Table, int UnitExp,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Quantity);
public sealed record LevelCheck(int Level, int Limit, long? ExpNeeded, decimal? ExpHeld, bool Eligible, string? Reason)
{
    public long? CurrentExp { get; init; }
    public int? LevelExp { get; init; }
    public IReadOnlyList<LevelMaterial> Materials { get; init; } = [];
}
