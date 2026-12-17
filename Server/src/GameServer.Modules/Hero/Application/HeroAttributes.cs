using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Hero;

// Component projection for the local roster. No inferred star, title, wash or suit bonus.
public sealed class HeroAttributes(AssetCatalog catalog)
{
    private static readonly int[] PowerKeys =
        [1,2,3,4,5,9,32,33,55,56,94,95,96,97,98,99,100,101,170,171,175,176,177,178,179];

    public RosterView Apply(RosterView roster,LocalProfile? profile=null)
    {
        var policy=catalog.Attributes();
        if (policy is null) return roster;
        var evolution=catalog.Evolution();
        var refinement=catalog.Refinement();
        // HeroFormationData.updateUnionMap also knows partners and buddies.
        // Only deployed positions exist in this server's current formation.
        var deployed=roster.Heroes.Where(h=>h.Slot is >=1 and <=6)
            .SelectMany(h=>new[]{h.TemplateId,h.PrototypeId}).ToHashSet();
        var book=profile?.Wardrobe?.BrightBookEffects;
        bool inconsistent=book==null && profile?.FashionRights.Any(r=>r.Placement!=null)==true;
        return roster with { Heroes=roster.Heroes.Select(h=>h with {
            Attributes=inconsistent && h.Slot!=null ? null :
                Calculate(h,policy,evolution,refinement,deployed,book) }).ToArray() };
    }

    public static HeroAttributeView? Calculate(HeroEntry hero, AttributePolicy policy, EvolutionPolicy? evolution,
        RefinementPolicy? refinement=null,IReadOnlySet<int>? deployed=null,BookEffects? book=null)
    {
        var rules=policy.Rules;
        if (hero.Star!=0 || !rules.Heroes.TryGetValue(hero.TemplateId,out var row) ||
            hero.PrototypeId!=row.PrototypeId) return null;
        var values=new Dictionary<int,double>();
        void Add(int key,double value) => values[key]=values.GetValueOrDefault(key)+value;
        foreach (var (key,value) in row.Base) Add(key,value);
        foreach (var (key,value) in row.Grow ?? []) Add(key,value*(hero.Level-1));
        foreach (var (key,value) in row.Progress ?? []) Add(key,value*hero.EvolveStep);
        foreach (var (key,value) in row.UpgradeBase ?? []) Add(key,value);
        foreach (var (step,gift) in row.Gifts ?? [])
        {
            if (step>hero.EvolveStep) break;
            foreach (var pair in gift.Additions ?? []) Add((int)pair[0],pair[1]);
        }

        List<int>? active=null;
        if (row.UnionIds is { } ids && hero.Slot!=null)
        {
            if (rules.Unions==null || deployed==null || hero.Slot is <1 or >6) return null;
            active=[];
            // HeroAttrInfo._calculateUnionAttr adds ordinary arm effects first,
            // preserving reader order within each group and repeated affixes.
            foreach (bool equipment in new[]{true,false})
            foreach (int id in ids)
            {
                if (!rules.Unions.TryGetValue(id,out var link)) return null;
                if ((link.Type==2)!=equipment) continue;
                var enabled=link.Type switch
                {
                    1=>link.Members.All(deployed.Contains),
                    2=>hero.Arms.Any(a=>a.Position is >=1 and <=4 && link.Members.Contains(a.TemplateId)),
                    4=>link.GroupUserId is int group && deployed.Contains(group) &&
                        link.Members.Count(deployed.Contains)>=link.ConditionNum,
                    _=>false
                };
                if (!enabled) continue;
                active.Add(id);
                foreach (var pair in link.Additions) Add((int)pair[0],pair[1]);
            }
        }
        var arms=new Dictionary<int,double>();
        var hasStrengthGifts=false;
        var hasRefinement=false;
        void AddArm(int key,double amount) => arms[key]=arms.GetValueOrDefault(key)+amount;
        if (hero.Slot!=null)
        {
            foreach (var item in hero.Arms)
            {
                if (item.Position is <1 or >4 || item.Level is not int level ||
                    rules.Arms?.GetValueOrDefault(item.TemplateId) is not { } factors ||
                    factors.AtLevel(level) is not { } arm) return null;
                foreach (var (key,value) in arm) AddArm(key,value);
                var refine=refinement?.Rules.Arms.GetValueOrDefault(item.TemplateId);
                if (item.RefinementLevel>0)
                {
                    if (refine==null) return null;
                    hasRefinement=true;
                    foreach (var gain in refine.Gains) AddArm((int)gain[0],gain[1]*item.RefinementLevel);
                }
                // ArmInfo adds gift_attrMap separately, after the ordinary base row.
                // Keep repeated affixes in reader order. Never alter the bag's base values.
                foreach (var (threshold,gift) in factors.StrengthGifts ?? [])
                {
                    if (threshold>level) break;
                    if (gift.Additions is not { Length:>0 }) return null;
                    hasStrengthGifts=true;
                    foreach (var pair in gift.Additions)
                    {
                        var key=(int)pair[0];
                        arms[key]=arms.GetValueOrDefault(key)+pair[1];
                    }
                }
                foreach (var (threshold,gift) in refine?.Gifts ?? [])
                {
                    if (threshold>item.RefinementLevel) break;
                    if (gift.Additions is not {Length:>0}) return null;
                    hasRefinement=true;
                    foreach (var pair in gift.Additions) AddArm((int)pair[0],pair[1]);
                }
            }
        }
        // AttrCalculateUtil adds this position source after arms, even for an
        // empty equipment slot. Keep the percentage operations separate until floor.
        var bonus=hero.Slot is >=1 and <=6 && book?.Affixes.Count>0 ? book : null;
        double Extra(int key) => bonus?.Affixes.GetValueOrDefault(key) ?? 0;
        double Flat(int key) => values.GetValueOrDefault(key)+arms.GetValueOrDefault(key)+Extra(key);
        double Factor(int key) => values.GetValueOrDefault(key)/10000+1+arms.GetValueOrDefault(key)/10000+Extra(key)/10000;
        double Raw(int key)
        {
            var rate=key is >=1 and <=10 ? Factor(key+10) : 1;
            var final=key switch { 1=>111,4=>114,5=>115,9=>109,_=>0 };
            var percent=key switch { 1=>174,4 or 5=>173,9=>172,_=>0 };
            return (Flat(key)*rate+Flat(final))*Factor(percent);
        }

        var rule=evolution?.Rules.GetValueOrDefault((hero.TemplateId,hero.EvolveStep+1));
        if (rule?.PrototypeId!=hero.PrototypeId) rule=null;
        HeroAttributeValue Display(int key)
        {
            var current=Math.Floor(Raw(key));
            double? preview=null;
            // HeroProgressUIAdapter intentionally does not recalculate the post-commit gift list.
            if (rule?.NewTemplateId is int id)
            {
                if (rules.Heroes.TryGetValue(id,out var target) && target.PrototypeId==hero.PrototypeId)
                {
                    var growth=target.Grow?.GetValueOrDefault(key) ?? 0;
                    preview=Math.Floor(target.Base.GetValueOrDefault(key)+growth*(hero.Level-1)+
                        (target.Progress?.GetValueOrDefault(key) ?? 0)*hero.EvolveStep+growth);
                }
            }
            else if (rule!=null) preview=current+(row.Progress?.GetValueOrDefault(key) ?? 0);
            return new(key,current,row.Grow?.GetValueOrDefault(key) ?? 0,preview);
        }
        var raw=LuaBattleMath.CombatPower(PowerKeys.Select(k=>(Raw(k),rules.Weights.GetValueOrDefault(k))));
        var revision=hasRefinement ? $"{policy.Revision}/{refinement!.Revision}" : policy.Revision;
        var scope=hasRefinement ? "hero_and_refined_arm" : hasStrengthGifts ? "hero_arm_and_strength_gifts"
            : arms.Count>0 ? "hero_and_arm_base" : "hero_base";
        if (bonus!=null)
        {
            revision+="/"+bonus.Revision;
            scope="hero_with_bright_book";
        }
        return new(revision,hero.OwnerRevision.ToString(System.Globalization.CultureInfo.InvariantCulture),scope,raw,
            row.Display.Concat(rules.Tri).Select(Display).ToArray(),rule?.RuleId,rule==null ? null : evolution!.Revision)
            {ActiveUnionIds=active?.ToArray(),EvaluatedUnionIds=active==null ? null : row.UnionIds};
    }
}
