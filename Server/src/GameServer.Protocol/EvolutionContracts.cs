using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record EvolutionCost(int TemplateId, int Count);
public sealed record MaterialCount(
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Held,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal Owned);
// This read model deliberately carries no offer, recipe, eligibility or payment revision.
public sealed record HeroMaterialStock(
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long HeroId,
    int TemplateId, int Level, int EvolveStep,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Revision,
    Dictionary<int,MaterialCount> Items, Dictionary<int,MaterialCount> Heroes);
public sealed record EvolutionRule(int TemplateId, int Step, int RuleId, int RequiredLevel,
    int? Copper, EvolutionCost Item, EvolutionCost? Extra, EvolutionCost? Hero,
    int? NewTemplateId, int PrototypeId, bool? MainOnly, bool? AdvancedGate, int? NewPrototypeId=null);
public sealed record EvolutionPolicy(string Revision, IReadOnlyDictionary<(int TemplateId,int Step),EvolutionRule> Rules);
public sealed record EvolutionMaterial(int Slot, int TemplateId, int Required,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Held, string Table)
{
    // BagGuidePanel shows total HTID ownership. Held is the eligible payment subset.
    [JsonNumberHandling(JsonNumberHandling.WriteAsString)]
    public decimal Owned { get; init; } = Held;
}
// A spending preview only. Each accepted step still has its own authoritative receipt.
public sealed record EvolutionPlan(int[] RuleIds, int Copper, EvolutionCost[] Items);
public sealed record EvolutionQuote(long Revision, string ConfigRevision, int TemplateId, int Step,
    int RuleId, int RequiredLevel, int Copper, int NewTemplateId, EvolutionMaterial[] Materials, string? Reason)
{
    public bool Eligible => Reason is null;
    public EvolutionPlan? Automatic { get; init; }
}
public sealed record EvolveHero(long HeroId, int RuleId, long Revision, string ConfigRevision, Guid RequestId);
public sealed record EvolutionResult(long Revision, long HeroId, int NewStep, int TemplateId,
    int CopperSpent, long[] ConsumedHeroIds);
