using Microsoft.Data.Sqlite;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record EvolutionInputs(long Revision,string ConfigRevision,EvolutionRule Rule,int Level,bool Main,
    long Copper,Dictionary<int,long> Items,long[] Candidates,long OwnedHeroes)
{
    public IReadOnlyDictionary<int,decimal>? LotQuantities { get; init; }
}

public sealed partial class SqliteAssetRepository
{
    // Common condition for the guide counters and the transaction. Never
    // expose candidate IDs through the read-only material snapshot.
    private const string CanConsumeHero="""
        h.id<>$hero AND h.is_main=0 AND h.level=1 AND h.exp=0 AND h.evolve_step=0 AND h.star=0
        AND NOT EXISTS(SELECT 1 FROM formation_slots f WHERE f.character_id=$owner AND f.hero_instance_id=h.id)
        AND NOT EXISTS(SELECT 1 FROM equipment_instances e WHERE e.character_id=$owner AND e.hero_id=h.id)
        """;

    public HeroMaterialStock ReadMaterialStock(string account,long heroId)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var owner=Owner(db,tx,account);
        var state=ReadLevelInputs(db,tx,owner,heroId);
        using var step=Command(db,tx,"SELECT evolve_step FROM hero_instances WHERE character_id=$owner AND id=$hero",
            ("$owner",owner.Id),("$hero",heroId));
        int evolve=checked((int)(long)step.ExecuteScalar()!);
        var items=state.Quantities.ToDictionary(p=>p.Key,p=>new MaterialCount(p.Value,p.Value));
        foreach (var (tid,count) in LotQuantities(db,tx,owner.Id))
        {
            long held=state.Quantities.GetValueOrDefault(tid);
            items[tid]=new(held,held+count);
        }
        var heroes=new Dictionary<int,MaterialCount>();
        using var counts=Command(db,tx,$"""
            SELECT h.template_id,SUM(CASE WHEN {CanConsumeHero} THEN 1 ELSE 0 END),COUNT(*)
            FROM hero_instances h WHERE h.character_id=$owner GROUP BY h.template_id
            """,("$owner",owner.Id),("$hero",heroId));
        using (var rows=counts.ExecuteReader())
            while (rows.Read()) heroes.Add(rows.GetInt32(0),new(rows.GetInt64(1),rows.GetInt64(2)));
        tx.Commit();
        return new(heroId,state.TemplateId,state.Level,evolve,owner.Revision,items,heroes);
    }

    private static EvolutionInputs ReadInputs(SqliteConnection db,SqliteTransaction tx,long owner,long revision,
        long heroId,EvolutionPolicy? policy)
    {
        using var hero=Command(db,tx,"""
            SELECT template_id,prototype_id,level,evolve_step,is_main FROM hero_instances
            WHERE character_id=$owner AND id=$hero
            """,("$owner",owner),("$hero",heroId));
        int level;
        bool main;
        EvolutionRule rule;
        using (var row=hero.ExecuteReader())
        {
            if (!row.Read()) throw new GameFault(404,"hero_unavailable");
            if (policy==null || !policy.Rules.TryGetValue((row.GetInt32(0),row.GetInt32(3)+1),out var found)
                || row.GetInt32(1)!=found.PrototypeId)
                throw new GameFault(503,"evolution_unverified");
            rule=found;
            level=row.GetInt32(2);
            main=row.GetBoolean(4);
        }
        using var wallet=Command(db,tx,"SELECT balance FROM wallet_balances WHERE character_id=$owner AND currency_id='copper'",
            ("$owner",owner));
        if (wallet.ExecuteScalar() is not long copper) throw new GameFault(409,"wallet_unavailable");
        var items=new Dictionary<int,long>();
        using var stacks=Command(db,tx,"""
            SELECT item_template_id,quantity FROM inventory_stacks
            WHERE character_id=$owner AND item_template_id IN ($item,$extra)
            """,("$owner",owner),("$item",rule.Item.TemplateId),("$extra",rule.Extra?.TemplateId));
        using (var rows=stacks.ExecuteReader())
            while (rows.Read()) items.Add(rows.GetInt32(0),rows.GetInt64(1));
        var candidates=new List<long>();
        long ownedHeroes=0;
        if (rule.Hero is { } cost)
        {
            using var total=Command(db,tx,"""
                SELECT count(*) FROM hero_instances WHERE character_id=$owner AND template_id=$template
                """,("$owner",owner),("$template",cost.TemplateId));
            ownedHeroes=(long)total.ExecuteScalar()!;
            // V4 has no wash, buddy or reserve state. Check every formation mode,
            // including non-main rows, and never consume the target or equipped heroes.
            using var eligible=Command(db,tx,$"""
                SELECT h.id FROM hero_instances h WHERE h.character_id=$owner AND h.template_id=$template
                AND {CanConsumeHero}
                ORDER BY h.id
                """,("$owner",owner),("$template",cost.TemplateId),("$hero",heroId));
            using var rows=eligible.ExecuteReader();
            while (rows.Read()) candidates.Add(rows.GetInt64(0));
        }
        return new(revision,policy.Revision,rule,level,main,copper,items,candidates.ToArray(),ownedHeroes);
    }

    public EvolutionQuote ReadEvolution(string account,long heroId,EvolutionPolicy? policy,
        Func<EvolutionInputs,EvolutionQuote> evaluate)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var owner=Owner(db,tx,account);
        var quote=evaluate(ReadInputs(db,tx,owner.Id,owner.Revision,heroId,policy) with
            {LotQuantities=LotQuantities(db,tx,owner.Id)});
        tx.Commit();
        return quote;
    }

    public EvolutionResult Evolve(string account,EvolveHero request,Func<EvolutionPolicy?> readPolicy,
        Func<EvolutionInputs,EvolutionQuote> evaluate) =>
        Write<EvolutionResult>(account,request.RequestId,request.Revision,"hero_evolve",JsonSerializer.Serialize(request),
            request.ConfigRevision,(db,tx,id,_) =>
            {
                // Write has already resolved replays and rejected conflicting or stale requests.
                // A committed receipt is independent of the current Config DB.
                var policy=readPolicy();
                if (request.ConfigRevision!=policy?.Revision) throw new GameFault(409,"catalog_changed");
                var input=ReadInputs(db,tx,id,request.Revision,request.HeroId,policy);
                var quote=evaluate(input);
                if (quote.RuleId!=request.RuleId) throw new GameFault(409,"evolution_changed");
                if (quote.Reason!=null) throw new GameFault(409,quote.Reason);
                var key=request.RequestId.ToString("N");
                void Spend(string kind,int template,long instance,long count) =>
                    Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,$kind,$tid,$instance,$delta)",
                        ("$id",id),("$key",key),("$kind",kind),("$tid",template),("$instance",instance),("$delta",-count));
                foreach (var cost in quote.Materials.Where(m=>m.Slot!=2))
                {
                    using var debit=Command(db,tx,cost.Held==cost.Required
                        ? "DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item AND quantity=$n"
                        : "UPDATE inventory_stacks SET quantity=quantity-$n WHERE character_id=$id AND item_template_id=$item AND quantity>$n",
                        ("$id",id),("$item",cost.TemplateId),("$n",cost.Required));
                    if (debit.ExecuteNonQuery()!=1) throw new GameFault(409,"insufficient_materials");
                    Spend("item",cost.TemplateId,0,cost.Required);
                }
                foreach (var hero in input.Candidates)
                {
                    using var remove=Command(db,tx,"DELETE FROM hero_instances WHERE character_id=$id AND id=$hero AND is_main=0",
                        ("$id",id),("$hero",hero));
                    if (remove.ExecuteNonQuery()!=1) throw new GameFault(409,"evolution_changed");
                    Spend("hero",input.Rule.Hero!.TemplateId,hero,1);
                }
                using var pay=Command(db,tx,"""
                    UPDATE wallet_balances SET balance=balance-$price
                    WHERE character_id=$id AND currency_id='copper' AND balance>=$price RETURNING balance
                    """,("$id",id),("$price",quote.Copper));
                if (pay.ExecuteScalar() is not long after) throw new GameFault(409,"insufficient_copper");
                Execute(db,tx,"""
                    UPDATE hero_instances SET template_id=$target,evolve_step=$step,revision=revision+1
                    WHERE id=$hero AND character_id=$id;
                    INSERT INTO hero_evolutions VALUES($id,$key,$hero,$old,$target,$step,$rule,$price,$after);
                    """,("$id",id),("$key",key),("$hero",request.HeroId),("$old",quote.TemplateId),
                    ("$target",quote.NewTemplateId),("$step",quote.Step),("$rule",quote.RuleId),
                    ("$price",quote.Copper),("$after",after));
                return new(request.Revision+1,request.HeroId,quote.Step,quote.NewTemplateId,quote.Copper,input.Candidates);
            });
}
