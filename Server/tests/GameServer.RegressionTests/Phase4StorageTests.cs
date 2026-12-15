using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Economy;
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
    }
}
