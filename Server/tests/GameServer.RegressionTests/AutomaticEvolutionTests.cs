using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    // Synthetic rules exercise the private game's payment contract, never baseline prices.
    [Fact]
    public void AutomaticEvolutionQuotesAPayablePrefixAndReplaysEachStepExactlyOnce()
    {
        Limits();
        rewards.Grant(id,new("fixture","auto-progress","1"),new([new("copper",16)],
            [new(10010,6),new(10012,3)],[new("hero",500,1,500)]));
        var hero=profiles.ReadRoster(account).Heroes.Single(h=>!h.IsMain);
        var service=new HeroEvolution(new SqliteAssetRepository(database),catalog);
        var first=new EvolutionRule(500,1,701,1,5,new(10010,2),new(10012,1),null,null,500,false,false);
        var next=first with { Step=2,RuleId=702,Copper=7 };
        var last=first with { Step=3,RuleId=703 };
        void Seed(params EvolutionRule[] rules)
        {
            using var config=new SqliteDatabase(path+".catalog.sqlite3").Open();
            using var tx=config.BeginTransaction();
            Execute(config,tx,"""
                INSERT INTO evolution_rules VALUES($r,$json) ON CONFLICT(revision_id) DO UPDATE SET rules_json=$json;
                INSERT OR IGNORE INTO active_config VALUES('evolution',$r);
                """,("$r",Revision),("$json",JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        Seed(first with {RequiredLevel=2});
        Assert.Null(service.Quote(account,hero.Id).Automatic);
        foreach (var stop in new[] {next with {Hero=new(500,1)},next with {NewTemplateId=501,NewPrototypeId=500},
            next with {RequiredLevel=2},next with {AdvancedGate=true},next with {Extra=new(10012,3)},
            next with {Item=new(10014,1)},next with {MainOnly=true},next with {Copper=12}})
        {
            Seed(first,stop,last);
            Assert.Equal([701],service.Quote(account,hero.Id).Automatic!.RuleIds);
        }
        Seed(first,next,last);
        var quote=service.Quote(account,hero.Id);
        var plan=Assert.IsType<EvolutionPlan>(quote.Automatic);
        Assert.Equal([701,702],plan.RuleIds);
        Assert.Equal(12,plan.Copper);
        Assert.Equal([new EvolutionCost(10010,4),new EvolutionCost(10012,2)],plan.Items);
        Assert.Equal(16,profiles.Read(account)!.Copper);
        var command=new EvolveHero(hero.Id,701,quote.Revision,quote.ConfigRevision,Guid.NewGuid());
        var receipt=service.Evolve(account,command);
        Assert.Equal(1,receipt.NewStep);
        Assert.Equal(receipt.Revision,service.Evolve(account,command).Revision);
        // No catalog tables after a restart. Only the exact committed request
        // may succeed, with no second debit or dependency on current prices.
        var offline=new HeroEvolution(new SqliteAssetRepository(new SqliteDatabase(path)),
            new AssetCatalog(new SqliteDatabase(":memory:")));
        var replay=offline.Evolve(account,command);
        Assert.Equal((receipt.Revision,receipt.NewStep,receipt.CopperSpent),
            (replay.Revision,replay.NewStep,replay.CopperSpent));
        Reject("request_conflict",()=>offline.Evolve(account,command with {RuleId=702}));
        Reject("stale_profile",()=>offline.Evolve(account,command with {RequestId=Guid.NewGuid()}));
        var second=command with {RuleId=702,RequestId=Guid.NewGuid()};
        Reject("stale_profile",()=>service.Evolve(account,second));
        Assert.Equal(11,profiles.Read(account)!.Copper);
        Assert.Equal([702],service.Quote(account,hero.Id).Automatic!.RuleIds);
        second=second with {Revision=receipt.Revision};
        Assert.Equal(2,service.Evolve(account,second).NewStep);
        Assert.Equal(2,service.Evolve(account,second).NewStep);
        var reopened=new HeroEvolution(new SqliteAssetRepository(database),catalog);
        var final=reopened.Quote(account,hero.Id);
        Assert.Null(final.Automatic);
        Assert.Equal("insufficient_copper",final.Reason);
        Assert.Equal(4,profiles.Read(account)!.Copper);
        Assert.Equal(quote.Revision+2,final.Revision);
        Assert.Equal(2,final.Materials.Single(m=>m.Slot==1).Held);
        Assert.Equal(1,final.Materials.Single(m=>m.Slot==3).Held);
    }
}
