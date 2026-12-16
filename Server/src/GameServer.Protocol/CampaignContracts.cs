using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record StageRule(int Id, int Limit, int[]? Opens=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? MaxStars=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? WinCost=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? NormalPlayerReward=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? EntryCost=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? RequiredLevel=null);
public sealed record ChapterRule(int Id, int Kind, [property:JsonRequired] int Level,
    long? PeakForce, int[]? Requires, StageRule[] Stages, int[]? Opens=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? Scores=null);
public sealed record CampaignMilestone(int Chapters, int ItemId, int Icon);
public sealed record CampaignRules(ChapterRule[] Chapters, CampaignMilestone[]? Milestones,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? SweepItemId=null)
{
    [JsonIgnore] public string? SweepRevision { get; init; }
}
public sealed record OpponentSlot(int Position,long MonsterId,int PrototypeId,int CommonSkill,int AngrySkill);
public sealed record StageOpponents(int StageId,int TeamId,OpponentSlot[] Members);
public sealed record OpponentView(string CampaignRevision,string OpponentRevision,StageOpponents Team);
// First unmet condition only. These checks never authorize spending or a drop.
public sealed record SweepCheck(string Status,int? RequiredLevel=null);
// Display only. Never submit or accept this snapshot as spending authority.
public sealed record StageQuote(int WinCost,int? EntryCost,int? RequiredLevel,bool? Affordable,int? SweepLabel)
{
    public int? WinRemainder=>WinCost-EntryCost;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? PlayerExp { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SweepCheck? Sweep { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SweepCheck? QuickSweep { get; init; }
}
public sealed record CampaignStage(int Id, bool? Open, int Limit, int? Remaining,
    int? Stars=null,int? EliteBits=null,int? MaxStars=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] StageQuote? Quote=null);
public sealed record CampaignChapter(int Id, int Kind, bool? Open, int Passed, CampaignStage[] Stages,
    int? Stars=null,int[]? Scores=null);
public sealed record MainHeroProgress(int Level,long Exp,long AppliedExp);
public sealed record VictoryReceipt(long Revision,int ChapterId,int StageId,int Passed,int BestStars,
    int BestBits,int Remaining,long Execution,MainHeroProgress? Progress=null);
public sealed record VictoryHistory(Guid BattleId,int ChapterId,int StageId,long Revision,int Stars,int EliteBits,
    int BestStars,int BestBits,int Spent,long Execution,int Remaining,long SettledAt,string ConfigRevision,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] MainHeroProgress? Progress=null,
    bool HasReplay=false);
public sealed record CampaignProgress(int Index, int Chapters, int ItemId, int Icon, int Current, int Total,
    string? ClaimRevision=null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ClaimCampaign(int Chapters, long Revision, string ClaimRevision, Guid RequestId);
public sealed record CampaignReceipt(long Revision, int Chapters, int ItemId);
public sealed record CampaignView(long Revision, string? ConfigRevision, string Status, int Level,
    int? Completed, CampaignProgress? Milestone, CampaignChapter[] Chapters)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? SweepRevision { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public long? AttemptsValidUntil { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public long? ServerTime { get; init; }
}

// Local playback data. The server retains its RNG, stats and catalog inputs.
public sealed record ReplayState(int Id,double Hp,double Power,bool Dead);
public sealed record ReplayHit(int Id,int Flags,double Damage,double Cure,double Applied,double Gain,double Drain,double KillPower);
public sealed record ReplayTurn(int Round,int Actor,int Skill,int Index,bool Fired,double CostDelta,double Gain,
    double Drain,ReplayHit[] Hits,int DrawCount,ReplayState[] After);
public sealed record ReplayPosition(int Actor,bool Enemy,int Position,int? Cell);
public sealed record CampaignReplay(Guid BattleId,int StageId,int Round,ReplayTurn[] Turns,ReplayPosition[] Positions);
