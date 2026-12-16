using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Modules.Inventory;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public class Phase4StorageTests
{
    private static string NewDatabase()
    {
        var folder = Environment.GetEnvironmentVariable("TRANKY_TEST_ARTIFACTS") ?? Path.GetTempPath();
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"phase4-{Guid.NewGuid():N}.sqlite3");
    }

    [Fact]
    public void StandaloneRejectsDriftBeforeMigratingAnExistingV4Database()
    {
        // Synthetic DDL. Expected hash produced by Tools/backup_database.py.
        var path=NewDatabase();
        var metadata=path+".revisions.json";
        File.WriteAllText(metadata,"""
            {"accountSchema":2,"playerSchema":4,"assetSchema":1,
             "playerSchemaSha256":"93ad46d7ae39595f0e538cc113568a7ef8bfa5d9e67f9fd0b5f8d6ba9024a095"}
            """);
        using var db=new SqliteDatabase(path).Open();
        void Apply(string statement)
        {
            using var tx=db.BeginTransaction();
            Execute(db,tx,statement);
            tx.Commit();
        }
        Apply("""
            CREATE TABLE local_dev_schema(id INTEGER PRIMARY KEY,version INTEGER); INSERT INTO local_dev_schema VALUES(1,4);
            CREATE TABLE asset_schema(id INTEGER PRIMARY KEY,version INTEGER); INSERT INTO asset_schema VALUES(1,1);
            CREATE TABLE sample(id INTEGER PRIMARY KEY, label TEXT); CREATE INDEX idx_sample ON sample(label);
            """);
        Assert.Throws<InvalidDataException>(()=>CharacterMigration.VerifyStandalone(path,metadata));
        Apply("PRAGMA user_version=2");
        CharacterMigration.VerifyStandalone(path,metadata);
        Apply("INSERT INTO sample VALUES(1,'fixture')");
        CharacterMigration.VerifyStandalone(path,metadata);
        Apply("UPDATE asset_schema SET version=2");
        Assert.Throws<InvalidDataException>(()=>CharacterMigration.VerifyStandalone(path,metadata));
        Apply("UPDATE asset_schema SET version=1; ALTER TABLE sample ADD COLUMN extra TEXT");
        Assert.Throws<InvalidDataException>(()=>CharacterMigration.VerifyStandalone(path,metadata));
        using var before=Command(db,null,"SELECT count(*) FROM sqlite_master WHERE name='campaign_daily_windows'");
        Assert.Equal(0L,before.ExecuteScalar());
    }

    [Fact]
    public void MigrationKeepsAccountSessionCharacterBalanceAndFormationThroughRestart()
    {
        string path = NewDatabase();
        var store = new SqliteAccountStore(path);
        store.Initialize();
        var player = store.CreatePlayer("prior_account", "test-hash", initializePrototypeLineup: false);
        var session = store.CreateSession(player);
        using (var db = new SqliteDatabase(path).Open())
        using (var tx = db.BeginTransaction(deferred: false))
        {
            Execute(db, tx, """
                CREATE TABLE local_dev_schema(id INTEGER PRIMARY KEY,version INTEGER NOT NULL);
                INSERT INTO local_dev_schema VALUES(1,1);
                CREATE TABLE local_dev_characters (
                    uid INTEGER PRIMARY KEY, account_id TEXT NOT NULL, name TEXT NOT NULL,
                    name_key TEXT NOT NULL, template_id INTEGER NOT NULL, created_at INTEGER NOT NULL,
                    formation_slot INTEGER, revision INTEGER NOT NULL, guide_id INTEGER NOT NULL,
                    level INTEGER NOT NULL, exp INTEGER NOT NULL, execution INTEGER NOT NULL,
                    copper INTEGER NOT NULL, gold INTEGER NOT NULL
                );
                INSERT INTO local_dev_characters VALUES(45,$p,'Vi','VI',2,1700000000,1,9,10601,7,42,66,88,99);
                """, ("$p", player.Id));
            tx.Commit();
        }

        new ProfileStorageFixture(path).Initialize();
        var restarted = new ProfileStorageFixture(path);
        restarted.Initialize();
        var profile = Assert.IsType<LocalProfile>(restarted.Read(player.Id));
        Assert.Equal(new LocalProfile(45,"Vi",2,1700000000,1,9,10601,7,42,66,88,99), profile);
        Assert.Equal(player.Id,new SqliteAccountStore(path).Authenticate(session.Token));
        var hero = Assert.Single(restarted.ReadRoster(player.Id).Heroes);
        Assert.Equal(1, hero.Slot);
        Assert.Equal(7, hero.Level);
        Assert.Equal(99, new EconomyStorageFixture(path).Wallet(player.Id).Balances["gold"]);

        using var migrated = new SqliteDatabase(path).Open();
        using var integrity = Command(migrated, null, "PRAGMA integrity_check");
        Assert.Equal("ok", integrity.ExecuteScalar());
        using var foreignKeys = Command(migrated, null, "PRAGMA foreign_key_check");
        using var violations = foreignKeys.ExecuteReader();
        Assert.False(violations.Read());
    }

    [Fact]
    public void FrameSelectionRequiresOwnershipAndSurvivesRestart()
    {
        var path = NewDatabase();
        var accounts = new SqliteAccountStore(path);
        accounts.Initialize();
        var first = accounts.CreatePlayer("frame_owner", "fixture-hash");
        var second = accounts.CreatePlayer("frame_other", "fixture-hash");
        var profiles = new ProfileStorageFixture(path);
        profiles.Initialize();
        var actor = profiles.Create(first.Id, 1, "An");
        profiles.Create(second.Id, 2, "Chi");
        var database = new SqliteDatabase(path);
        using (var db = database.Open())
        using (var tx = db.BeginTransaction(deferred: false))
        {
            // Synthetic entitlements. Production never grants frames on character creation.
            Execute(db, tx, "INSERT INTO character_head_frames VALUES($id,81,0),($id,82,0)", ("$id", actor.Uid));
            tx.Commit();
        }
        var service = new CharacterService(new SqliteCharacterRepository(database), new ConfigCatalog(path + ".catalog.sqlite3"));
        Assert.Equal("frame_unavailable", Assert.Throws<GameFault>(() => service.SetHeadFrame(second.Id, new(81, 1))).Code);
        var firstSelection = service.SetHeadFrame(first.Id, new(81, 1));
        Assert.Equal(2, firstSelection.Revision);
        Assert.Equal(81, service.SetHeadFrame(first.Id, new(81, 1)).HeadFrame);
        Assert.Equal("stale_profile", Assert.Throws<GameFault>(() => service.SetHeadFrame(first.Id, new(82, 1))).Code);
        Assert.Equal(82, service.SetHeadFrame(first.Id, new(82, 2)).HeadFrame);
        profiles.Initialize();
        var restored = new ProfileStorageFixture(path).Read(first.Id)!;
        Assert.Equal(82, restored.HeadFrame);
        Assert.Equal([81, 82], restored.OwnedFrames);
        Assert.Equal(0, service.SetHeadFrame(first.Id, new(0, restored.Revision)).HeadFrame);
        Assert.Equal(4, profiles.Read(first.Id)!.Revision);
        Assert.Empty(profiles.Read(second.Id)!.OwnedFrames);
    }

    [Fact]
    public void ItemBagRoutesOnlyKnownTemplatesAndPreservesOtherStacks()
    {
        string path = NewDatabase();
        var accounts = new SqliteAccountStore(path);
        accounts.Initialize();
        var owner = accounts.CreatePlayer("bag_owner", "fixture-hash");
        var other = accounts.CreatePlayer("bag_other", "fixture-hash");
        var profiles = new ProfileStorageFixture(path);
        profiles.Initialize();
        var player = profiles.Create(owner.Id, 1, "An");
        profiles.Create(other.Id, 2, "Bao");
        var economy = new EconomyStorageFixture(path);
        var bag = new ItemBag(new SqliteInventoryReader(new SqliteDatabase(path)));
        var reward = new RewardBundle([], [new(10000, 5), new(20000, 2), new(20001, 3),
            new(30001, 9007199254740993L), new(40001, 7), new(1100001, 1)]);
        var origin = new RewardOrigin("fixture", "bag", "once");
        Assert.True(economy.Grant(player.Uid, origin, reward));
        Assert.False(economy.Grant(player.Uid, origin, reward));
        var result = bag.Read(owner.Id);
        Assert.Equal(["item_normal", "item_direct", "item_randgift", "item_godarm_gem"], result.Items.Select(x => x.Table));
        Assert.Equal(9007199254740993L, result.Items[2].Quantity);
        Assert.Equal(2, result.OtherStacks);
        Assert.Equal(6, economy.Inventory(owner.Id).Items.Count);
        Assert.Empty(bag.Read(other.Id).Items);
    }

    [Fact]
    public async Task RetriedRewardCommitsAtMostOnceAndOverflowRollsBackTheEntireGrant()
    {
        string path = NewDatabase();
        var accounts = new SqliteAccountStore(path);
        accounts.Initialize();
        var first = accounts.CreatePlayer("wallet_owner", "test-hash");
        var second = accounts.CreatePlayer("wallet_other", "test-hash");
        var profiles = new ProfileStorageFixture(path);
        profiles.Initialize();
        var actor = profiles.Create(first.Id, 1, "Vu");
        var other = profiles.Create(second.Id, 2, "An");
        var economy = new EconomyStorageFixture(path);
        var origin = new RewardOrigin("fixture", "unique", "day-one");
        var bundle = new RewardBundle([new("gold",20)], [new(123,4)]);

        var outcomes = await Task.WhenAll(Task.Run(() => economy.Grant(actor.Uid, origin, bundle)),
                                          Task.Run(() => economy.Grant(actor.Uid, origin, bundle)));
        Assert.Single(outcomes, applied => applied);
        Assert.Equal(new ItemStack(123,4), Assert.Single(economy.Inventory(first.Id).Items));
        Assert.Empty(economy.Inventory(second.Id).Items);
        Assert.Equal(20, profiles.Read(first.Id)!.Gold);
        Assert.Equal(0, profiles.Read(second.Id)!.Gold);
        Assert.Equal("reward_payload_conflict", Assert.Throws<GameFault>(() =>
            economy.Grant(actor.Uid, origin, new RewardBundle([new("gold",21)], []))).Code);

        var otherHero = Assert.Single(profiles.ReadRoster(second.Id).Heroes);
        Assert.Equal("hero_unavailable", Assert.Throws<GameFault>(() =>
            profiles.SetFormation(first.Id,1,actor.Revision,otherHero.Id)).Code);
        using (var db = new SqliteDatabase(path).Open())
        using (var tx = db.BeginTransaction(deferred: false))
        {
            Assert.Throws<SqliteException>(() => Execute(db, tx, """
                INSERT INTO formation_slots VALUES($id,'main',1,$hero)
                """, ("$id", actor.Uid), ("$hero", otherHero.Id)));
        }

        var overflow = new RewardOrigin("fixture", "overflow", "day-one");
        var wrong = new RewardBundle([new("copper",5),new("gold",long.MaxValue)], [new(222,1)]);
        Assert.Equal("balance_limit", Assert.Throws<GameFault>(() => economy.Grant(actor.Uid, overflow, wrong)).Code);
        var afterRestart = new EconomyStorageFixture(path);
        Assert.Equal(0, afterRestart.Wallet(first.Id).Balances["copper"]);
        Assert.Equal(new ItemStack(123,4), Assert.Single(afterRestart.Inventory(first.Id).Items));
        Assert.True(afterRestart.Grant(actor.Uid, overflow, new RewardBundle([new("copper",5)], [])));
        Assert.Equal(5, profiles.Read(first.Id)!.Copper);
        Assert.NotEqual(actor.Uid, other.Uid);
    }

    [Fact]
    public void CatalogRowsMustMatchSeedEvenWhenRevisionIdsAreUnchanged()
    {
        var path=NewDatabase();
        var seed=path+" seed.sqlite3";
        var file=path+".json";
        File.WriteAllText(file,"""{"version":"1.4.4199","function_node":[{"id":106,"require_lv":"60"}]}""");
        var catalog=new ConfigCatalog(path);
        catalog.Initialize(file);
        var revision=catalog.FindUnlock(106)!.Revision;
        File.WriteAllText(file,System.Text.Json.JsonSerializer.Serialize(new {catalog=new {function_node=revision}}));
        var storage=new SqliteDatabase(path);
        using (var db=storage.Open())
        using (var copy=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=seed,Pooling=false}.ToString()))
        {
            copy.Open();
            db.BackupDatabase(copy);
        }
        var seedBytes=File.ReadAllBytes(seed);
        catalog.VerifyActiveRevisions(file,seed);
        void Change(string sql)
        {
            using var db=storage.Open();
            using var cmd=Command(db,null,sql);
            cmd.ExecuteNonQuery();
        }
        Change("UPDATE feature_unlocks SET required_level=1 WHERE node_id=106");
        Assert.Null(catalog.FindUnlock(106));
        Assert.Throws<InvalidDataException>(()=>catalog.VerifyActiveRevisions(file,seed));
        Change("UPDATE feature_unlocks SET required_level=60 WHERE node_id=106");
        Assert.Equal(revision,catalog.FindUnlock(106)!.Revision);
        catalog.VerifyActiveRevisions(file,seed);
        Change("CREATE TABLE unexpected_rule(id INTEGER PRIMARY KEY)");
        Assert.Throws<InvalidDataException>(()=>catalog.VerifyActiveRevisions(file,seed));
        Assert.Throws<InvalidDataException>(()=>catalog.VerifyActiveRevisions(file,path+".missing"));
        Assert.False(File.Exists(path+".missing"));
        Assert.Equal(seedBytes,File.ReadAllBytes(seed));
    }

    [Fact]
    public void StandaloneRequiresExactlyTheSeededActiveRevisions()
    {
        string path=NewDatabase();
        string file=path+".json";
        File.WriteAllText(file,"""
            {"version":"1.4.4199","function_node":[{"id":106,"require_lv":"60"}]}
            """);
        var catalog=new ConfigCatalog(path);
        catalog.Initialize(file);
        var rule=Assert.IsType<UnlockRule>(catalog.FindUnlock(106));
        void Check(Dictionary<string,string> expected)
        {
            File.WriteAllText(file,System.Text.Json.JsonSerializer.Serialize(new {catalog=expected}));
            catalog.VerifyActiveRevisions(file);
        }
        Check(new() { ["function_node"]=rule.Revision });
        Assert.Throws<InvalidDataException>(()=>Check(new()));
        Assert.Throws<InvalidDataException>(()=>Check(new() { ["function_node"]="stale" }));
        Assert.Throws<InvalidDataException>(()=>Check(new() { ["function_node"]=rule.Revision,["extra"]="absent" }));
        Assert.Equal(rule,catalog.FindUnlock(106));
    }

    [Fact]
    public void MenuOnlyProjectsVerifiedLevelRulesAndPinsTheSelectedRevision()
    {
        var path=NewDatabase();
        var input=path+".json";
        var catalog=new ConfigCatalog(path);
        catalog.Initialize(null);
        Assert.Null(catalog.LevelSchedule());
        File.WriteAllText(input, """
            {"version":"1.4.4199","function_node":[{"id":133,"require_lv":"80"},
              {"id":4,"require_lv":"1"},{"id":20,"require_strongh_id":"100105"},
              {"id":12,"require_lv":"3","vip":"1"},{"id":15},{"id":17,"require_lv":"30"}]}
            """);
        catalog.Initialize(input);
        var schedule=Assert.IsType<LevelUnlockSchedule>(catalog.LevelSchedule());
        Assert.Equal(new[]{4},schedule.ForLevel(29).Open);
        Assert.Equal(new[]{4,17},schedule.ForLevel(30).Open);
        Assert.Equal(new[]{4,17},schedule.ForLevel(79).Open);
        var high=schedule.ForLevel(80);
        Assert.Equal(new[]{4,17,133},high.Open);
        Assert.Equal(80,high.Level);
        Assert.Equal(catalog.FindUnlock(133)!.Revision,high.Revision);
        File.WriteAllText(input, """{"version":"1.4.4199","function_node":[{"id":4,"require_lv":"2"}]}""");
        catalog.Initialize(input);
        Assert.Empty(catalog.LevelSchedule()!.ForLevel(1).Open);
        var pinned=new ConfigCatalog(path,high.Revision);
        Assert.Equal(high.Open,pinned.LevelSchedule()!.ForLevel(80).Open);
        using var db=new SqliteDatabase(path).Open();
        using var tx=db.BeginTransaction(deferred:false);
        Execute(db,tx,"UPDATE feature_unlocks SET required_level=1 WHERE node_id=133");
        tx.Commit();
        Assert.Null(pinned.LevelSchedule());
        Assert.Null(pinned.FindUnlock(133));
        Assert.Null(pinned.FindUnlock(4));
        Assert.Equal(2,catalog.FindUnlock(4)!.RequiredLevel);
        File.WriteAllText(input, """
            {"version":"1.4.4199","function_node":[{"id":133,"require_lv":"80"},
              {"id":4,"require_lv":"1"},{"id":20,"require_strongh_id":"100105"},
              {"id":12,"require_lv":"3","vip":"1"},{"id":15},{"id":17,"require_lv":"30"}]}
            """);
        Assert.Throws<InvalidDataException>(()=>catalog.Initialize(input));
        Assert.Equal(2,catalog.FindUnlock(4)!.RequiredLevel);
    }

    [Fact]
    public void StaticCatalogImportsAllowListedFieldsAndKeepsLastGoodRevision()
    {
        string path = NewDatabase();
        string input = path + ".json";
        File.WriteAllText(input, """
            {"version":"1.4.4199","function_node":[{"id":106,"require_lv":"60","require_strongh_id":"","vip":null}]}
            """);
        var catalog = new ConfigCatalog(path);
        catalog.Initialize(input);
        var rule = Assert.IsType<UnlockRule>(catalog.FindUnlock(106));
        Assert.Equal(60, rule.RequiredLevel);
        Assert.Null(rule.RequiredVip);
        Assert.True(catalog.HasStarterTemplate(2));
        Assert.False(catalog.HasStarterTemplate(3));

        File.WriteAllText(input, """
            {"version":"1.4.4199","function_node":[{"id":106,"require_lv":"1/2"}]}
            """);
        Assert.Throws<InvalidDataException>(() => catalog.Initialize(input));
        Assert.Equal(rule, new ConfigCatalog(path).FindUnlock(106));

        File.WriteAllText(input, """
            {"version":"1.4.4199","function_node":[{"id":106,"require_lv":1,"require_mission_id":"7"}]}
            """);
        Assert.Throws<InvalidDataException>(() => catalog.Initialize(input));
        Assert.Equal(rule, catalog.FindUnlock(106));
        Assert.Empty(catalog.LevelSchedule()!.ForLevel(59).Open);
        Assert.Equal(new[]{106},catalog.LevelSchedule()!.ForLevel(60).Open);
        Assert.Equal(new[]{106},catalog.LevelSchedule()!.ForLevel(61).Open);
    }
}
