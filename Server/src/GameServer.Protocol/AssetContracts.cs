namespace TranKyLoanThe.GameServer.Protocol;

public sealed record FragmentRule(int SourceId, string Kind, int TargetId, int? Required, int? PrototypeId);
public sealed record FragmentStack(int TemplateId, long Quantity, string Kind, int TargetId, int? Required, bool Ready);
public sealed record EquipmentEntry(long Id, int TemplateId, int? Level, long? HeroId, int? Position, long Revision);
public sealed record OwnedAssets(long Revision, string? ConfigRevision, IReadOnlyList<FragmentStack> Fragments,
    IReadOnlyList<EquipmentEntry> Equipment, int? HeroCapacity, int? EquipmentCapacity);
public sealed record ComposeFragments(int TemplateId, int Count, long Revision, string? ConfigRevision, Guid RequestId)
{
    public const int Maximum = 99999; // BagFragmentCompose.USEMAX
}
public sealed record CompositionResult(long Revision, int SourceId, long Spent, string Kind, int TargetId,
    int Count, IReadOnlyList<long> InstanceIds);
public sealed record RemoveFromFormation(int Slot, long HeroId, long Revision, Guid RequestId);
public sealed record RemovalResult(long Revision, int Slot, long HeroId);
public sealed record LevelInputs(int CharacterLevel, int TemplateId, bool IsMain, int Level, long TotalExp,
    IReadOnlyDictionary<int,long> Quantities);
public sealed record LevelCheck(int Level, int Limit, long? ExpNeeded, decimal? ExpHeld, bool Eligible, string? Reason);
