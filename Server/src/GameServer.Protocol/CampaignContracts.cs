using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record StageRule(int Id, int Limit, int[]? Opens=null);
public sealed record ChapterRule(int Id, int Kind, [property:JsonRequired] int Level,
    long? PeakForce, int[]? Requires, StageRule[] Stages, int[]? Opens=null);
public sealed record CampaignMilestone(int Chapters, int ItemId, int Icon);
public sealed record CampaignRules(ChapterRule[] Chapters, CampaignMilestone[]? Milestones);
public sealed record CampaignStage(int Id, bool? Open, int Limit, int? Remaining);
public sealed record CampaignChapter(int Id, int Kind, bool? Open, int Passed, CampaignStage[] Stages);
public sealed record CampaignProgress(int Index, int Chapters, int ItemId, int Icon, int Current, int Total,
    string? ClaimRevision=null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ClaimCampaign(int Chapters, long Revision, string ClaimRevision, Guid RequestId);
public sealed record CampaignReceipt(long Revision, int Chapters, int ItemId);
public sealed record CampaignView(long Revision, string? ConfigRevision, string Status, int Level,
    int? Completed, CampaignProgress? Milestone, CampaignChapter[] Chapters);
