using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReinforceEquipment(long EquipmentId, long EquipmentRevision, string Mode, long Revision,
    string ConfigRevision, Guid RequestId);
public sealed record ReinforcementOffer(string Mode, int TargetLevel, long Copper, bool Affordable);
public sealed record ReinforcementQuote(long EquipmentId, int TemplateId, long EquipmentRevision,
    long Revision, string ConfigRevision, int Level, int Limit, int? CurrentCost, ReinforcementOffer[] Offers,
    string? Reason);
public sealed record ReinforcementResult(long Revision, long EquipmentId, long EquipmentRevision,
    int OldLevel, int NewLevel, long Copper, long Balance);
