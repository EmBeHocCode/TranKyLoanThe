using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record GrowthPrize(int Type, [property:JsonRequired] int TemplateId, int Amount, int? PrototypeId = null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? InitialLevel=null);
public sealed record GrowthTier(int Id, [property:JsonRequired] int OpenLevel, int Level, GrowthPrize[] Reward, GrowthPrize[]? RewardAfter);
public sealed record GrowthRules(int NodeId, string Cutoff, GrowthTier[] Rows);
public sealed record GrowthEntry(int Id, int Level, bool Claimed, bool CanClaim, bool Supported, GrowthPrize[] Reward);
public sealed record GrowthView(long Revision, string ConfigRevision, bool AllClaimed, IReadOnlyList<GrowthEntry> Entries);
public sealed record ClaimGrowth(int Level, long Revision, string ConfigRevision);
public sealed record GrowthReceipt(long Revision, int Level);
