using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

public sealed class HeroEvolution(SqliteAssetRepository assets, AssetCatalog catalog)
{
    public EvolutionQuote Quote(string account,long heroId)
    {
        if (heroId<1) throw new GameFault(400,"invalid_hero");
        var policy=catalog.Evolution();
        return assets.ReadEvolution(account,heroId,policy,state =>
        {
            var quote=Evaluate(state);
            return quote.Eligible ? quote with { Automatic=Plan(state,policy!) } : quote;
        });
    }

    // Only repeat ordinary steps against the exact stacks shown on this page.
    // Changing template, sacrificing a hero or introducing an unseen material
    // requires a fresh manual decision. No write is performed by the preview.
    private static EvolutionPlan? Plan(EvolutionInputs state, EvolutionPolicy policy)
    {
        var rule=state.Rule;
        var remaining=new Dictionary<int,long>(state.Items);
        var rules=new List<int>();
        var totals=new Dictionary<int,int>();
        int copper=0;
        while (rule.Hero is null && (rule.NewTemplateId??rule.TemplateId)==rule.TemplateId
               && rule.PrototypeId==state.Rule.PrototypeId && rule.Copper is >=0
               && rule.Copper.Value<=int.MaxValue-copper)
        {
            var step=Evaluate(state with { Rule=rule, Items=remaining, Copper=state.Copper-copper });
            if (!step.Eligible || step.Materials.Any(m=>m.Required>int.MaxValue-totals.GetValueOrDefault(m.TemplateId)))
                break;
            rules.Add(rule.RuleId);
            copper+=step.Copper;
            foreach (var material in step.Materials)
            {
                int id=material.TemplateId;
                remaining[id]-=material.Required;
                totals[id]=totals.GetValueOrDefault(id)+material.Required;
            }
            if (rule.Step==int.MaxValue || !policy.Rules.TryGetValue((rule.TemplateId,rule.Step+1),out rule))
                break;
        }
        return rules.Count==0 ? null : new(rules.ToArray(),copper,
            totals.Select(p=>new EvolutionCost(p.Key,p.Value)).ToArray());
    }

    public EvolutionResult Evolve(string account,EvolveHero request)
    {
        if (request.HeroId<1 || request.RuleId<1 || request.ConfigRevision?.Length!=64)
            throw new GameFault(400,"invalid_evolution");
        return assets.Evolve(account,request,catalog.Evolution(),Evaluate);
    }

    // HeroProxy.isHeroCanProgress, HeroInfo.getProgressId and HeroProgressUIAdapter.
    // Server-side duplicate selection order is unknown. Only accept an exact set.
    private static EvolutionQuote Evaluate(EvolutionInputs state)
    {
        var r=state.Rule;
        var materials=new List<EvolutionMaterial>();
        string? reason=state.Level<r.RequiredLevel ? "hero_level_required" :
            r.AdvancedGate!=false || (r.MainOnly==true && !state.Main) ||
            (state.Main && r.NewTemplateId!=null && r.NewTemplateId!=r.TemplateId) ?
                "evolution_gate_unverified" : null;
        void Item(int slot,EvolutionCost cost)
        {
            var held=state.Items.GetValueOrDefault(cost.TemplateId);
            materials.Add(new(slot,cost.TemplateId,cost.Count,held,ItemBagCatalog.TableFor(cost.TemplateId)!)
                {Owned=held+(state.LotQuantities?.GetValueOrDefault(cost.TemplateId)??0)});
            if (held<cost.Count) reason??="insufficient_materials";
        }
        Item(1,r.Item);
        if (r.Hero is { } hero)
        {
            var count=state.Candidates.Length;
            materials.Add(new(2,hero.TemplateId,hero.Count,count,"hero"){Owned=state.OwnedHeroes});
            if (count<hero.Count) reason??="insufficient_heroes";
            if (count>hero.Count) reason??="ambiguous_hero_cost";
        }
        if (r.Extra!=null) Item(3,r.Extra);
        if (state.Copper<r.Copper) reason??="insufficient_copper";
        return new(state.Revision,state.ConfigRevision,r.TemplateId,r.Step,r.RuleId,r.RequiredLevel,
            r.Copper!.Value,r.NewTemplateId??r.TemplateId,materials.ToArray(),reason);
    }
}
