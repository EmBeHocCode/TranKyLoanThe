using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Persistence;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed class CharacterRenameStorageTests
{
    [Fact]
    public async Task PaidRenameIsAtomicAndRetriedOnlyOnce()
    {
        var path = Path.Combine(Environment.GetEnvironmentVariable("TRANKY_TEST_ARTIFACTS") ?? Path.GetTempPath(),
            $"rename-{Guid.NewGuid():N}.sqlite3");
        var prior = new SqliteAccountStore(path);
        prior.Initialize();
        var player = prior.CreatePlayer("name_actor","fixture-hash");
        var other = prior.CreatePlayer("name_other","fixture-hash");
        var profiles = new ProfileStorageFixture(path);
        profiles.Initialize();
        var first = profiles.Create(player.Id,1,"Binh");
        profiles.Create(other.Id,2,"Lan");
        var json = path + ".rules.json";
        File.WriteAllText(json,"""
            {"baseline":"1.4.4199","record":1,"table":"current_config","fields":{"name_change_cost":"1|0,9999|100"}}
            """);
        var catalog = new ProfilePolicyCatalog(new SqliteDatabase(path + ".catalog.sqlite3"));
        catalog.Initialize(json);
        var repository = new SqliteCharacterRepository(new SqliteDatabase(path));
        var service = new CharacterRename(repository,catalog);
        var renamed = service.Apply(player.Id,"Nhat",first.Revision);
        Assert.Equal(1,renamed.RenameCount);
        Assert.Equal(0,renamed.Gold);

        var economy = new EconomyStorageFixture(path);
        economy.Grant(first.Uid,new("fixture","rename-gold","none"),new([new("gold",120)],[]));
        Assert.Equal("name_used",Assert.Throws<GameFault>(() => service.Apply(player.Id,"LAN",renamed.Revision)).Code);
        Assert.Equal(120,profiles.Read(player.Id)!.Gold);
        Assert.Equal(1,profiles.Read(player.Id)!.RenameCount);

        var results = await Task.WhenAll(Task.Run(() => service.Apply(player.Id,"Phong",renamed.Revision)),
            Task.Run(() => service.Apply(player.Id,"Phong",renamed.Revision)));
        Assert.Equal(results[0],results[1]);
        Assert.Equal(20,results[0].Gold);
        Assert.Equal(2,results[0].RenameCount);
        Assert.Equal("stale_profile",Assert.Throws<GameFault>(() => service.Apply(player.Id,"Phuc",renamed.Revision)).Code);

        var restored = new ProfileStorageFixture(path);
        restored.Initialize();
        Assert.Equal(results[0],restored.Read(player.Id));
        Assert.Equal("Lan",restored.Read(other.Id)!.Name);
        using var db = new SqliteDatabase(path).Open();
        using var receipts = SqliteDatabase.Command(db,null,"SELECT COUNT(*),SUM(gold_cost) FROM character_renames");
        using var row = receipts.ExecuteReader();
        Assert.True(row.Read());
        Assert.Equal(2,row.GetInt32(0));
        Assert.Equal(100,row.GetInt32(1));
    }
}
