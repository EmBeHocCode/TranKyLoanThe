using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

// Steps 0 supplies explicit stacks. Direct commands specify 1 or 10 and no client costs.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RefineEquipment(long EquipmentId, long EquipmentRevision, int? Steps,
    SortedDictionary<int,int>? Materials, long Revision, string ConfigRevision, Guid RequestId);
public sealed record RefinementMaterial(int TemplateId, int UnitExp,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Quantity);
public sealed record RefinementOffer(int Steps, SortedDictionary<int,int> Materials, bool Affordable);
public sealed record RefinementQuote(long EquipmentId, long EquipmentRevision, long Revision, string ConfigRevision,
    int TemplateId, int Level, int Limit, int CurrentExp, int? LevelExp, bool Manual, int? SingleLevel,
    int? MultiVip, RefinementMaterial[] Materials, RefinementOffer[] Offers);
public sealed record RefinementResult(long Revision, long EquipmentId, long EquipmentRevision, int Level,
    long TotalExp, SortedDictionary<int,int> Consumed);
