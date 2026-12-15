using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

// Read-only eligibility follows HeroProxy.isHeroCanLevelUp. The server's material
// selection, excess EXP handling and billing order have not been verified.
public sealed class HeroProgression(SqliteAssetRepository assets, AssetCatalog catalog)
{
    public LevelCheck Check(string account, long heroId)
    {
        if (heroId < 1) throw new GameFault(400,"invalid_hero");
        var state = assets.ReadLevelInputs(account,heroId);
        if (state.IsMain) throw new GameFault(409,"main_hero");
        var rules = catalog.LevelRules() ?? throw new GameFault(503,"level_policy_unavailable");
        return Evaluate(state,rules);
    }

    public static LevelCheck Evaluate(LevelInputs hero, LevelRules rules)
    {
        var factor = rules.Factor;
        int limit = checked((int)Math.Min(Math.Floor(factor[0]/10000.0 * hero.CharacterLevel + factor[1]),factor[2]));
        // This array is keyed by template on the client. Only current_config.exp_item
        // defines display order. It is not a billing priority.
        var materials = rules.ItemExp.Select(pair=>new LevelMaterial(pair.Key,
            ItemBagCatalog.TableFor(pair.Key) ?? throw new GameFault(503,"level_policy_unavailable"),
            pair.Value,hero.Quantities.GetValueOrDefault(pair.Key))).ToArray();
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
        long remaining = required - earned;
        decimal available = 0;
        foreach (var item in materials)
            available += (decimal)item.UnitExp * item.Quantity;
        return new(hero.Level,limit,remaining,available,available>=remaining,available<remaining ? "item_limit" : null)
            { CurrentExp=earned,LevelExp=required,Materials=materials };
    }
}
