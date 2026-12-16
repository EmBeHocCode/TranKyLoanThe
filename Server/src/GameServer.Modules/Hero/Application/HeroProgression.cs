using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

// HeroProxy.isHeroCanLevelUp checks aggregate EXP. A payable offer additionally
// requires an explicit item settlement. Never infer order or excess EXP.
public sealed class HeroProgression(SqliteAssetRepository assets, AssetCatalog catalog)
{
    // CopyProxy.getCopyExp is the nominal reward before level-cap clipping.
    public static long CampaignReward(int level,int reward)
    {
        if (level<1 || reward<0) throw new GameFault(409,"player_reward_unverified");
        return (long)level*reward;
    }

    // CopyProxy.getCopyExp -> HeroInfo.addExp. exp_0 is included in level 1.
    public static MainHeroProgress CampaignExp(LevelRules rules,int template,int level,long exp,int reward)
    {
        if (rules.PlayerLevelLimit is not int cap || cap<1 || reward<0 ||
            !rules.HeroCurves.TryGetValue(template,out var curveId) ||
            !rules.Curves.TryGetValue(curveId,out var curve) || cap>curve.Length ||
            curve[0]<0 || curve.Skip(1).Take(cap-1).Any(cost=>cost<=0))
            throw new GameFault(409,"player_curve_unverified");
        if (level<1 || level>cap || exp<0 || exp>int.MaxValue)
            throw new GameFault(409,"player_exp_mismatch");
        long floor=curve.Take(level).Sum(n=>(long)n);
        if (exp<floor || (level==cap ? exp!=floor : exp>=floor+curve[level]))
            throw new GameFault(409,"player_exp_mismatch");
        long total=exp+CampaignReward(level,reward);
        while (level<cap && total>=floor+curve[level])
            floor+=curve[level++];
        if (level==cap) total=floor;
        // The current profile contract serializes cumulative EXP as Int32.
        if (total>int.MaxValue) throw new GameFault(409,"player_exp_out_of_range");
        return new(level,(int)total,(int)(total-exp));
    }

    public HeroMaterialStock Materials(string account,long heroId) => heroId>0
        ? assets.ReadMaterialStock(account,heroId) : throw new GameFault(400,"invalid_hero");

    public LevelCheck Check(string account, long heroId)
    {
        if (heroId < 1) throw new GameFault(400,"invalid_hero");
        var state = assets.ReadLevelInputs(account,heroId);
        if (state.IsMain) throw new GameFault(409,"main_hero");
        var policy = catalog.Levels() ?? throw new GameFault(503,"level_policy_unavailable");
        return Evaluate(state,policy.Rules) with {HeroId=heroId,TemplateId=state.TemplateId,
            Revision=state.Revision,ConfigRevision=policy.Revision};
    }

    public LevelResult LevelUp(string account, LevelHero request)
    {
        if (request.HeroId<1 || request.Mode is not ("single" or "auto") || request.ConfigRevision?.Length!=64 ||
            request.CostIndex is <0)
            throw new GameFault(400,"invalid_level_request");
        var policy=catalog.Levels();
        return assets.LevelUp(account,request,state=>
        {
            if (state.IsMain) throw new GameFault(409,"main_hero");
            if (policy==null || request.ConfigRevision!=policy.Revision) throw new GameFault(409,"catalog_changed");
            var check=Evaluate(state,policy.Rules);
            if (!check.Eligible) throw new GameFault(409,check.Reason!);
            return check.Offers.SingleOrDefault(x=>x.Mode==request.Mode && x.CostIndex==request.CostIndex)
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
                p.TargetLevel>limit || p.ItemsOnly!=true) continue;
            int index=0;
            foreach (var cost in (p.AlternativeCosts??[]).Prepend(p.ItemCost))
            {
                if (cost.All(x=>hero.Quantities.GetValueOrDefault(x.Key)>=x.Value))
                {
                    if (rules.ResolveTotal(p,curve,limit,cost) is long total)
                        offers.Add(new(p.Mode,p.TargetLevel,total,cost,p.GrantedExp,p.AlternativeCosts==null ? null : index));
                    break;
                }
                index++;
            }
        }
        return new(hero.Level,limit,remaining,available,available>=remaining,available<remaining ? "item_limit" : null)
            { CurrentExp=earned,LevelExp=required,Materials=materials,Offers=offers };
    }
}
