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
        return assets.ReadEvolution(account,heroId,catalog.Evolution(),Evaluate);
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
