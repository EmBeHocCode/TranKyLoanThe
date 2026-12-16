using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record StageRule(int Id, int Limit, int[]? Opens=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? MaxStars=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? WinCost=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? NormalPlayerReward=null);
public sealed record ChapterRule(int Id, int Kind, [property:JsonRequired] int Level,
    long? PeakForce, int[]? Requires, StageRule[] Stages, int[]? Opens=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? Scores=null);
public sealed record CampaignMilestone(int Chapters, int ItemId, int Icon);
public sealed record CampaignRules(ChapterRule[] Chapters, CampaignMilestone[]? Milestones);
public sealed record OpponentSlot(int Position,int MonsterId,int PrototypeId,int CommonSkill,int AngrySkill);
public sealed record StageOpponents(int StageId,int TeamId,OpponentSlot[] Members);
public sealed record OpponentView(string CampaignRevision,string OpponentRevision,StageOpponents Team);
public sealed record CampaignStage(int Id, bool? Open, int Limit, int? Remaining,
    int? Stars=null,int? EliteBits=null,int? MaxStars=null);
public sealed record CampaignChapter(int Id, int Kind, bool? Open, int Passed, CampaignStage[] Stages,
    int? Stars=null,int[]? Scores=null);
public sealed record MainHeroProgress(int Level,int Exp,int AppliedExp);
public sealed record VictoryReceipt(long Revision,int ChapterId,int StageId,int Passed,int BestStars,
    int BestBits,int Remaining,long Execution,MainHeroProgress? Progress=null);
public sealed record VictoryHistory(Guid BattleId,int ChapterId,int StageId,long Revision,int Stars,int EliteBits,
    int BestStars,int BestBits,int Spent,long Execution,int Remaining,long SettledAt,string ConfigRevision,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] MainHeroProgress? Progress=null);
public sealed record CampaignProgress(int Index, int Chapters, int ItemId, int Icon, int Current, int Total,
    string? ClaimRevision=null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ClaimCampaign(int Chapters, long Revision, string ClaimRevision, Guid RequestId);
public sealed record CampaignReceipt(long Revision, int Chapters, int ItemId);
public sealed record CampaignView(long Revision, string? ConfigRevision, string Status, int Level,
    int? Completed, CampaignProgress? Milestone, CampaignChapter[] Chapters);
