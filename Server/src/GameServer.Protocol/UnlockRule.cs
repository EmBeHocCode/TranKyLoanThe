namespace TranKyLoanThe.GameServer.Protocol;

public sealed record UnlockRule(int NodeId, int? RequiredLevel, int? RequiredStage, int? RequiredVip, string Revision);
