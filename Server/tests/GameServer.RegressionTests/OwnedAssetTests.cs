using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Inventory;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

// Synthetic prices, templates, entitlements and capacities. No production seed.
public sealed class OwnedAssetTests
{
    private readonly string path = Path.Combine(Environment.GetEnvironmentVariable("TRANKY_TEST_ARTIFACTS")
        ?? Path.GetTempPath(), $"assets-{Guid.NewGuid():N}.sqlite3");
    private readonly string account, other;
    private readonly long id;
    private readonly SqliteDatabase database;
    private readonly EconomyStorageFixture rewards;
    private readonly ProfileStorageFixture profiles;
    private readonly AssetCatalog catalog;
    private readonly FormationService formation;
    private AssetInventory Inventory => new(new SqliteAssetRepository(database), catalog);
    private static readonly string Revision = new('b',64);

    public OwnedAssetTests()
    {
        var accounts = new SqliteAccountStore(path);
        accounts.Initialize();
        account = accounts.CreatePlayer("owner","fixture-hash").Id;
        other = accounts.CreatePlayer("second","fixture-hash").Id;
        profiles = new ProfileStorageFixture(path);
        profiles.Initialize();
        profiles.Initialize();
        id = profiles.Create(account,1,"An").Uid;
        profiles.Create(other,2,"Van");
        database = new SqliteDatabase(path);
        rewards = new EconomyStorageFixture(path);
        var config = new SqliteDatabase(path + ".catalog.sqlite3");
        catalog = new AssetCatalog(config);
        catalog.Initialize(null);
        var slots = new FormationPolicyCatalog(config);
        File.WriteAllText(path+".json","""
            {"baseline":"1.4.4199","record":1,"table":"current_config","fields":{
              "discharge_level_limit":"30","battle_number_limit":"1|1,1|2,2|3,16|4,24|5,28|6"}}
            """);
        slots.Initialize(path+".json");
        formation = new FormationService(new SqliteCharacterRepository(database),slots,new SqliteAssetRepository(database));
        using var db = config.Open();
        using var tx = db.BeginTransaction();
        Execute(db,tx,"""
            INSERT INTO catalog_revisions VALUES($r,'synthetic','test');
            INSERT INTO active_config VALUES('fragments',$r);
            INSERT INTO fragment_rules VALUES($r,50001,'hero',555,5,554),($r,50002,'hero',556,NULL,NULL),
               ($r,3113001,'equipment',113001,3,NULL),($r,10006,'item',10007,2,NULL);
            """, ("$r", Revision));
        tx.Commit();
    }

    private void Change(string sql)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction();
        Execute(db,tx,sql,("$id",id));
        tx.Commit();
    }

    private void Limits() => Change("INSERT INTO character_bag_limits VALUES($id,'hero',3),($id,'equipment',1)");
    private static void Reject(string error, Action action) => Assert.Equal(error,Assert.Throws<GameFault>(action).Code);

    [Fact]
    public async Task SettlementAndCompositionAreAtomicOwnedAndReplayable()
    {
        var origin = new RewardOrigin("test","grant","1");
        var bundle = new RewardBundle([new("gold",3)], [new(50001,10),new(3113001,6),new(10006,2)],
            [new("hero",701,1,700),new("frame",9,1)]);
        Reject("capacity_unverified",()=>rewards.Grant(id,origin,bundle));
        Assert.Empty(rewards.Inventory(account).Items);
        Assert.Equal(0,profiles.Read(account)!.Gold);
        Limits();
        Assert.True(rewards.Grant(id,origin,bundle));
        Assert.False(rewards.Grant(id,origin,bundle));
        Assert.Equal([9],profiles.Read(account)!.OwnedFrames);
        Assert.Empty(profiles.Read(other)!.OwnedFrames);
        Assert.Equal(2,profiles.Read(account)!.Revision);
        Reject("frame_already_owned",()=>rewards.Grant(id,origin with { Key="duplicate" },new([new("gold",8)],[],[new("frame",9,1)])));
        Assert.Equal(3,profiles.Read(account)!.Gold);
        var request = new ComposeFragments(50001,1,2,Revision,Guid.NewGuid());
        Reject("insufficient_fragments",()=>Inventory.Compose(other,request with { Revision=1 }));
        Reject("recipe_unverified",()=>Inventory.Compose(account,request with { TemplateId=50002 }));
        Reject("catalog_changed",()=>Inventory.Compose(account,request with { ConfigRevision=new string('a',64) }));
        Reject("bag_full",()=>Inventory.Compose(account,request with { Count=2 }));
        var results = await Task.WhenAll(Task.Run(()=>Inventory.Compose(account,request)),
            Task.Run(()=>Inventory.Compose(account,request)));
        Assert.Equal(results[0].InstanceIds.Single(),results[1].InstanceIds.Single());
        Assert.Equal(3,profiles.ReadRoster(account).Heroes.Count);
        Assert.Equal(554,profiles.ReadRoster(account).Heroes.Single(x=>x.Id==results[0].InstanceIds.Single()).PrototypeId);
        Reject("request_conflict",()=>Inventory.Compose(account,request with { Count=2 }));
        Reject("stale_profile",()=>Inventory.Compose(account,request with { RequestId=Guid.NewGuid() }));
        Assert.Equal(5,Inventory.Read(account).Fragments.Single(x=>x.TemplateId==50001).Quantity);
        var gear = Inventory.Compose(account,new(3113001,1,3,Revision,Guid.NewGuid()));
        Assert.Equal(gear.InstanceIds.Single(),Assert.Single(Inventory.Read(account).Equipment).Id);
        Assert.Empty(Inventory.Read(other).Equipment);
        Reject("bag_full",()=>Inventory.Compose(account,new(3113001,1,4,Revision,Guid.NewGuid())));
        var item = Inventory.Compose(account,new(10006,1,4,Revision,Guid.NewGuid()));
        Assert.Equal(5,item.Revision);
        Assert.DoesNotContain(Inventory.Read(account).Fragments,x=>x.TemplateId==10006);
        Assert.Equal(1,rewards.Inventory(account).Items.Single(x=>x.TemplateId==10007).Quantity);
        profiles.Initialize();
        Assert.Equal(3,Inventory.Compose(account,request).Revision);
        Assert.Equal(5,profiles.Read(account)!.Revision);
        using var db = database.Open();
        using var fk = Command(db,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
        using var changes = Command(db,null,"SELECT count(*) FROM asset_changes");
        Assert.Equal(8L,changes.ExecuteScalar());
    }

    [Fact]
    public void BatchLimitMatchesTheQuantitySelector()
    {
        rewards.Grant(id,new("fixture","batch","1"),new([], [new(10006,199998)]));
        Reject("invalid_composition",()=>Inventory.Compose(account,new(10006,100000,1,Revision,Guid.NewGuid())));
        Assert.Equal(199998,Inventory.Compose(account,new(10006,99999,1,Revision,Guid.NewGuid())).Spent);
        Assert.Equal(99999,rewards.Inventory(account).Items.Single().Quantity);
    }

    [Fact]
    public void ReplacementDoesNotDisplaceAnEquippedHero()
    {
        Limits();
        rewards.Grant(id,new("fixture","gear","1"),new([],[],[new("hero",101,1,123),
            new("hero",102,1,124),new("equipment",113001,1)]));
        var heroes = profiles.ReadRoster(account).Heroes.Where(h=>!h.IsMain).ToArray();
        var board = formation.PlaceHero(account,2,heroes[0].Id,2);
        Assert.Equal(30,board.DischargeLevel);
        Change($"UPDATE equipment_instances SET hero_id={heroes[0].Id},position=1 WHERE character_id=$id");
        Reject("unequip_required",()=>formation.PlaceHero(account,2,heroes[1].Id,board.Revision,heroes[0].Id));
        Assert.Equal(heroes[0].Id,formation.ReadMainSlots(account).Slots[1].HeroId);
        Assert.Equal(board.Revision,profiles.Read(account)!.Revision);
    }

    [Fact]
    public void OverflowRestoresIngredients()
    {
        rewards.Grant(id,new("fixture","fail","1"),new([], [new(10006,2),new(10007,long.MaxValue)]));
        Reject("balance_limit",()=>Inventory.Compose(account,new(10006,1,1,Revision,Guid.NewGuid())));
        Assert.Equal(2,Inventory.Read(account).Fragments.Single().Quantity);
        Assert.Equal(1,profiles.Read(account)!.Revision);
    }

    [Fact]
    public void LevelCheckUsesCumulativeExpFourMaterialsAndAnOwnedNonMainHero()
    {
        var service = new HeroProgression(new SqliteAssetRepository(database),catalog);
        var main = profiles.ReadRoster(account).Heroes.Single();
        Reject("main_hero",()=>service.Check(account,main.Id));
        Reject("hero_unavailable",()=>service.Check(other,main.Id));
        Limits();
        rewards.Grant(id,new("fixture","exp","1"),new([],[],[new("hero",555,1,554)]));
        var hero = profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        Reject("level_policy_unavailable",()=>service.Check(account,hero.Id));
        var rules = new LevelRules([12500,1,9],new(){{10001,2},{10002,4},{10003,8},{10004,16}},
            new(){{555,1}},new(){{1,[0,20,35,60]}});
        var state = new LevelInputs(3,555,false,2,25,new Dictionary<int,long>{{10001,1},{10002,1},{10003,1},{10004,1}});
        var result = HeroProgression.Evaluate(state,rules);
        Assert.True(result.Eligible);
        Assert.Equal(4,result.Limit);
        Assert.Equal(30,result.ExpNeeded);
        Assert.Equal(30m,result.ExpHeld);
        Assert.Equal("level_limit",HeroProgression.Evaluate(state with {CharacterLevel=1},rules).Reason);
        Assert.Equal("item_limit",HeroProgression.Evaluate(state with {TotalExp=24},rules).Reason);
        Reject("hero_exp_inconsistent",()=>HeroProgression.Evaluate(state with {TotalExp=1},rules));
    }

    [Fact]
    public void RemovalPreservesHeroAndChecksLevelSlotOwnershipGearAndReplay()
    {
        Limits();
        rewards.Grant(id,new("fixture","1","1"),new([],[],[new("hero",101,1,123),new("equipment",113001,1)]));
        var hero = profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        var placed = formation.PlaceHero(account,2,hero.Id,2);
        var remove = new RemoveFromFormation(2,hero.Id,placed.Revision,Guid.NewGuid());
        Assert.Equal(30,formation.ReadSnapshot(account).Formation.DischargeLevel);
        Reject("discharge_level_limit",()=>formation.Remove(account,remove));
        Change("UPDATE characters SET level=30 WHERE id=$id");
        Reject("slot_unavailable",()=>formation.Remove(account,remove with { Slot=1 }));
        Reject("formation_changed",()=>formation.Remove(account,remove with { HeroId=hero.Id+100 }));
        Change("UPDATE equipment_instances SET hero_id=(SELECT id FROM hero_instances WHERE character_id=$id AND is_main=0),position=1 WHERE character_id=$id");
        Reject("unequip_required",()=>formation.Remove(account,remove));
        Change("UPDATE equipment_instances SET hero_id=NULL,position=NULL WHERE character_id=$id");
        var result = formation.Remove(account,remove);
        Assert.Equal(result,formation.Remove(account,remove));
        Assert.Equal(4,result.Revision);
        Assert.Null(formation.ReadSnapshot(account).Roster.Heroes.Single(x=>x.Id==hero.Id).Slot);
        Assert.Single(Inventory.Read(account).Equipment);
    }
}
