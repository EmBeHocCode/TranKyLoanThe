using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record GrowthPrize(int Type, [property:JsonRequired] int TemplateId, int Amount, int? PrototypeId = null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? InitialLevel=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? ExpireTime=null);
public sealed record GrowthTier(int Id, [property:JsonRequired] int OpenLevel, int Level, GrowthPrize[] Reward, GrowthPrize[]? RewardAfter);
public sealed record ActivityFrame(int Id, int FrameClass, GrowthPrize[]? Recycle);
public sealed record GrowthRules(int NodeId, string Cutoff, GrowthTier[] Rows,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] ActivityFrame[]? ActivityFrames=null);
public sealed record GrowthEntry(int Id, int Level, bool Claimed, bool CanClaim, bool Supported, GrowthPrize[] Reward,
    string Status,bool RewardUnverified);
public sealed record GrowthView(long Revision, string ConfigRevision, bool AllClaimed, IReadOnlyList<GrowthEntry> Entries)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? BlockReason { get; init; }
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ClaimGrowth(int Level, long Revision, string ConfigRevision);
public sealed record GrowthReceipt(long Revision, int Level);
