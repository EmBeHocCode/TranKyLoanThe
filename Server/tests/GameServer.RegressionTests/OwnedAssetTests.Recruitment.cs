using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Recruitment;
using TranKyLoanThe.GameServer.Persistence;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    private static JsonElement RecruitmentFixture()=>JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Fixtures","recruitment.fixture.json")));

    private void VerifyRecruitmentImport(AssetCatalog target,string directory,string input)
    {
        void Import(RecruitmentRules rules)
        {
            File.WriteAllText(input,JsonSerializer.Serialize(new {version="1.4.4199",recruitment=rules},JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        var rules=RecruitmentFixture().GetProperty("recruitment").Deserialize<RecruitmentRules>(JsonSerializerOptions.Web)!;
        var first=rules.Pools[0];
        var second=rules.Pools[1];
        Import(rules);
        var revision=target.Recruitment()!.Revision;
        var document=File.ReadAllText(input);
        foreach (var bad in new[]{"\"vipLevel\":\"0\"","\"VipLevel\":0","\"vipLevel\":0,\"vipLevel\":0"})
        {
            File.WriteAllText(input,document.Replace("\"vipLevel\":0",bad));
            Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
            Assert.Equal(revision,target.Recruitment()!.Revision);
        }
        Import(rules with {Pools=[second,first]});
        Assert.Equal(revision,target.Recruitment()!.Revision);
        foreach (var bad in new[]{rules with {VipId=0},rules with {VipLevel=null},rules with {CooldownReduction=-1},
            rules with {Pools=[first,first]},rules with {Pools=[first,second with {Id=3}]},
            rules with {Pools=[first with {Recovery=null},second]},rules with {Pools=[first with {Intervals=[1,1]},second]},
            rules with {Pools=[first with {Intervals=[0]},second]},rules with {Pools=[first with {BaseCount=-1},second]}})
        {
            Assert.Throws<InvalidDataException>(()=>Import(bad));
            Assert.Equal(revision,target.Recruitment()!.Revision);
        }
        Import(rules with {Pools=[first with {Intervals=[10,3]},second]});
        Assert.NotEqual(revision,target.Recruitment()!.Revision);
        var costs=RecruitmentFixture().GetProperty("costs").Deserialize<RecruitmentCosts[]>(JsonSerializerOptions.Web)!;
        var priced=rules with {Costs=costs};
        Import(priced);
        var priceRevision=target.Recruitment()!.Revision;
        Assert.NotEqual(revision,priceRevision);
        Assert.Equal(revision,target.Recruitment()!.CounterRevision);
        Import(priced with {Costs=costs.Reverse().ToArray()});
        Assert.Equal(priceRevision,target.Recruitment()!.Revision);
        var senior=costs[1];
        foreach (var invalid in new[]{senior with {FirstDiscount=false}, senior with {PoolId=1},
            senior with {Single=new(new(10011,1),null)},senior with {Single=new(new(10010,0),null)},
            senior with {Multi=senior.Multi with {Token=null}},senior with {Single=senior.Multi}})
        {
            Assert.Throws<InvalidDataException>(()=>Import(priced with {Costs=[invalid]}));
            Assert.Equal(priceRevision,target.Recruitment()!.Revision);
        }
        Import(rules);
        Assert.Equal(revision,target.Recruitment()!.Revision);
        // Corrupt an inactive price revision in this synthetic catalog only.
        using var db=new SqliteDatabase(path+".reviewed.sqlite3").Open();
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"UPDATE recruitment_rules SET rules_json='{}' WHERE revision_id=$r",("$r",priceRevision));
            tx.Commit();
        }
        Assert.Throws<InvalidDataException>(()=>Import(priced));
        Assert.Equal(revision,target.Recruitment()!.Revision);
    }

    private RecruitmentPolicy InstallRecruitmentFixture(RecruitmentRules rules)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(rules);
        var hash=Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
        using (var config=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=config.BeginTransaction())
        {
            Execute(config,tx,"""
                INSERT INTO catalog_revisions VALUES($r,'1.4.4199','recruitment-vip0');
                INSERT INTO recruitment_rules VALUES($r,$json);
                INSERT INTO active_config VALUES('recruitment',$r);
                """,("$r",hash),("$json",System.Text.Encoding.UTF8.GetString(bytes)));
            tx.Commit();
        }
        return new(hash,rules);
    }

    [Fact]
    public void RecruitmentRejectsDriftBeforeReadingAFreeDraw()
    {
        var rules=RecruitmentFixture().GetProperty("recruitment").Deserialize<RecruitmentRules>(JsonSerializerOptions.Web)!;
        var policy=InstallRecruitmentFixture(rules);
        Change($"INSERT INTO recruitment_counters VALUES($id,1,'{policy.CounterRevision}',0,0,0,0,1)");
        var service=new RecruitmentService(new(database),catalog,new GameClock(100));
        Assert.True(service.Read(account).Pools[0].Display!.FreeAvailable);
        using var db=new SqliteDatabase(path+".catalog.sqlite3").Open();
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"UPDATE recruitment_rules SET rules_json=json_set(rules_json,'$.CooldownReduction',500)");
            tx.Commit();
        }
        Reject("recruitment_unverified",()=>service.Read(account));
        Assert.Equal(1,profiles.Read(account)!.Revision);
    }

    [Fact]
    public void RecruitmentDisplaysOnlyOwnerStockAndKeepsFirstDiscountConditional()
    {
        var fixture=RecruitmentFixture();
        var rules=fixture.GetProperty("recruitment").Deserialize<RecruitmentRules>(JsonSerializerOptions.Web)! with {
            Costs=fixture.GetProperty("costs").Deserialize<RecruitmentCosts[]>(JsonSerializerOptions.Web)!};
        var policy=InstallRecruitmentFixture(rules);
        var service=new RecruitmentService(new(database),catalog,new GameClock(100));
        Change($"INSERT INTO recruitment_counters SELECT id,2,'{policy.CounterRevision}',2,0,0,0,1 FROM characters");
        Change($"INSERT INTO recruitment_counters VALUES($id,1,'{policy.CounterRevision}',3,0,0,0,1)");
        foreach (var row in fixture.GetProperty("priceCases").Deserialize<int[][]>()!)
        {
            Change("DELETE FROM inventory_stacks WHERE character_id=$id");
            int i=0;
            foreach (var tid in new[]{10010,10012,10014,10015})
            {
                int count=row[++i];
                if (count>0) Change($"INSERT INTO inventory_stacks VALUES($id,{tid},{count})");
            }
            var view=service.Read(account).Pools.Single(p=>p.PoolId==row[0]);
            Assert.Equal((row[5],row[6],row[7]==1),(view.Single!.TemplateId,view.Single.Required,view.Single.Enough));
            Assert.Equal((row[8],row[9],row[10]==1),(view.Multi!.TemplateId,view.Multi.Required,view.Multi.Enough));
            if (row[8]==10014) Assert.Equal(new DrawHint("token",10015,8,row[4],row[11]==1),view.IfFirstDiscount);
            else Assert.Null(view.IfFirstDiscount);
            Assert.Equal(0,service.Read(other).Pools[1].Multi!.Owned);
        }
        Change("""
            INSERT INTO reward_grants VALUES($id,'fixture','draw','1','fixture',99);
            INSERT INTO inventory_lots(character_id,item_template_id,quantity,acquired_at,source_kind,source_key,period_key)
              VALUES($id,10012,9007199254740993,99,'fixture','draw','1');
            UPDATE recruitment_counters SET used_free=0 WHERE character_id=$id;
            """);
        var free=service.Read(account).Pools[1];
        Assert.True(free.Display!.FreeAvailable);
        Assert.Null(free.Single);
        Assert.Equal("9007199254741003",JsonSerializer.SerializeToElement(free.Multi,JsonSerializerOptions.Web)
            .GetProperty("owned").GetString());
        Assert.Equal(1,profiles.Read(account)!.Revision);
    }

    [Fact]
    public void RecruitmentCountersAreReadOnlyOwnedAndBoundToTheReviewedSchedule()
    {
        var time=new GameClock(100);
        RecruitmentService Service()=>new(new SqliteRecruitmentReader(new SqliteDatabase(path)),catalog,time);
        Reject("recruitment_unverified",()=>Service().Read(account));
        var fixture=RecruitmentFixture();
        var rules=fixture.GetProperty("recruitment").Deserialize<RecruitmentRules>(JsonSerializerOptions.Web)!;
        var policy=InstallRecruitmentFixture(rules);
        Reject("missing_character",()=>Service().Read("missing"));
        Assert.All(Service().Read(account).Pools,p=>Assert.Equal("counter_unverified",p.Status));
        foreach (var v in fixture.GetProperty("cases").Deserialize<int[][]>()!)
        {
            using (var db=database.Open())
            using (var tx=db.BeginTransaction())
            {
                Execute(db,tx,"""
                    INSERT OR REPLACE INTO recruitment_counters VALUES($id,$pool,$r,$used,$last,$recovery,$draws,1)
                    """,("$id",id),("$pool",v[0]),("$r",policy.CounterRevision),("$used",v[1]),("$last",v[2]),("$recovery",v[3]),("$draws",v[4]));
                tx.Commit();
            }
            time.Now=v[5];
            var result=Service().Read(account);
            Assert.False(result.DrawSupported);
            var pool=Assert.Single(result.Pools,p=>p.PoolId==v[0]);
            Assert.Equal("read_only",pool.Status);
            Assert.Equal(new RecruitmentDisplay(v[6],v[7]==1,v[8],v[9],v[10],v[11]),pool.Display);
            Assert.All(Service().Read(other).Pools,p=>Assert.Null(p.Display));
        }
        CharacterMigration.Apply(database);
        Assert.All(Service().Read(account).Pools,p=>Assert.Equal(1,p.CounterRevision));
        time.Now=99;
        Assert.All(Service().Read(account).Pools,p=>Assert.Equal("clock_mismatch",p.Status));
        Change("UPDATE recruitment_counters SET config_revision=lower(hex(zeroblob(32))) WHERE character_id=$id");
        Assert.All(Service().Read(account).Pools,p=>Assert.Equal("catalog_changed",p.Status));
        Assert.Equal(1,profiles.Read(account)!.Revision);
    }
}
