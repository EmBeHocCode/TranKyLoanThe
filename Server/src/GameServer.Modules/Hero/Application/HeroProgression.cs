using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

// HeroProxy.isHeroCanLevelUp checks aggregate EXP. A payable offer additionally
// requires an explicit, exact item settlement. Never infer order or excess EXP.
public sealed class HeroProgression(SqliteAssetRepository assets, AssetCatalog catalog)
{
    public HeroMaterialStock Materials(string account,long heroId) => heroId>0
        ? assets.ReadMaterialStock(account,heroId) : throw new GameFault(400,"invalid_hero");

    public LevelCheck Check(string account, long heroId)
    {
        if (heroId < 1) throw new GameFault(400,"invalid_hero");
        var state = assets.ReadLevelInputs(account,heroId);
        if (state.IsMain) throw new GameFault(409,"main_hero");
        var policy = catalog.Levels() ?? throw new GameFault(503,"level_policy_unavailable");
        return Evaluate(state,policy.Rules) with {Revision=state.Revision,ConfigRevision=policy.Revision};
    }

    public LevelResult LevelUp(string account, LevelHero request)
    {
        if (request.HeroId<1 || request.Mode is not ("single" or "auto") || request.ConfigRevision?.Length!=64)
            throw new GameFault(400,"invalid_level_request");
        var policy=catalog.Levels();
        return assets.LevelUp(account,request,state=>
        {
            if (state.IsMain) throw new GameFault(409,"main_hero");
            if (policy==null || request.ConfigRevision!=policy.Revision) throw new GameFault(409,"catalog_changed");
            var check=Evaluate(state,policy.Rules);
            if (!check.Eligible) throw new GameFault(409,check.Reason!);
            return check.Offers.SingleOrDefault(x=>x.Mode==request.Mode)
                ?? throw new GameFault(409,"level_payment_unavailable");
        });
    }

    public static LevelCheck Evaluate(LevelInputs hero, LevelRules rules)
    {
        var factor = rules.Factor;
        int limit = checked((int)Math.Min(Math.Floor(factor[0]/10000.0 * hero.CharacterLevel + factor[1]),factor[2]));
        // This array is keyed by template on the client. Only current_config.exp_item
        // defines display order. It is not a billing priority.
        var materials = rules.ItemExp.Select(pair=>new LevelMaterial(pair.Key,
            ItemBagCatalog.TableFor(pair.Key) ?? throw new GameFault(503,"level_policy_unavailable"),
            pair.Value,hero.Quantities.GetValueOrDefault(pair.Key))
            {Owned=hero.Quantities.GetValueOrDefault(pair.Key)+(hero.LotQuantities?.GetValueOrDefault(pair.Key)??0)}).ToArray();
        var capped = new LevelCheck(hero.Level,limit,null,null,false,"level_limit") {Materials=materials};
        if (!rules.HeroCurves.TryGetValue(hero.TemplateId,out var curveId) ||
            !rules.Curves.TryGetValue(curveId,out var curve) || hero.Level >= curve.Length)
            return hero.Level>=limit ? capped : throw new GameFault(503,"exp_curve_unavailable");
        long previous = 0;
        for (int i=0;i<hero.Level;i++) previous = checked(previous + curve[i]);
        if (hero.TotalExp < previous) throw new GameFault(409,"hero_exp_inconsistent");
        var earned = hero.TotalExp-previous;
        int required = curve[hero.Level];
        if (hero.Level>=limit) return capped with { CurrentExp=earned,LevelExp=required };
        if (required<=0) throw new GameFault(503,"exp_curve_unavailable");
        if (earned>=required) throw new GameFault(409,"hero_exp_inconsistent");
        long remaining = required - earned;
        decimal available = 0;
        foreach (var item in materials)
            available += (decimal)item.UnitExp * item.Quantity;
        var offers=new List<LevelOffer>(2);
        foreach (var p in rules.Payments ?? [])
        {
            if (p.TemplateId!=hero.TemplateId || p.Level!=hero.Level || p.CurrentExp!=earned ||
                p.TargetLevel>limit || p.ItemsOnly!=true ||
                p.ItemCost.Any(x=>hero.Quantities.GetValueOrDefault(x.Key)<x.Value)) continue;
            var total=curve.Take(p.TargetLevel).Sum(x=>(long)x);
            var supplied=p.ItemCost.Sum(x=>(decimal)x.Value*rules.ItemExp[x.Key]);
            if (total-hero.TotalExp!=supplied) throw new GameFault(409,"level_payment_unavailable");
            offers.Add(new(p.Mode,p.TargetLevel,total,p.ItemCost));
        }
        return new(hero.Level,limit,remaining,available,available>=remaining,available<remaining ? "item_limit" : null)
            { CurrentExp=earned,LevelExp=required,Materials=materials,Offers=offers };
    }
}
