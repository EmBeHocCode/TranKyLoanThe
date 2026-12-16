using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record EvolutionCost(int TemplateId, int Count);
public sealed record EvolutionRule(int TemplateId, int Step, int RuleId, int RequiredLevel,
    int? Copper, EvolutionCost Item, EvolutionCost? Extra, EvolutionCost? Hero,
    int? NewTemplateId, int PrototypeId, bool? MainOnly, bool? AdvancedGate, int? NewPrototypeId=null);
public sealed record EvolutionPolicy(string Revision, IReadOnlyDictionary<(int TemplateId,int Step),EvolutionRule> Rules);
public sealed record EvolutionMaterial(int Slot, int TemplateId, int Required,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Held, string Table);
public sealed record EvolutionQuote(long Revision, string ConfigRevision, int TemplateId, int Step,
    int RuleId, int RequiredLevel, int Copper, int NewTemplateId, EvolutionMaterial[] Materials, string? Reason)
{
    public bool Eligible => Reason is null;
}
public sealed record EvolveHero(long HeroId, int RuleId, long Revision, string ConfigRevision, Guid RequestId);
public sealed record EvolutionResult(long Revision, long HeroId, int NewStep, int TemplateId,
    int CopperSpent, long[] ConsumedHeroIds);
