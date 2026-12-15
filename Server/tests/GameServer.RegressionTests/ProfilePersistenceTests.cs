using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public class ProfilePersistenceTests
{
    [Fact]
    public async Task ConcurrentCreateAndRetriedPlacementRemainAccountScoped()
    {
        string folder = Environment.GetEnvironmentVariable("TRANKY_TEST_ARTIFACTS")
            ?? Path.Combine(Path.GetTempPath(), "tranky-test-artifacts");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"profile-{Guid.NewGuid():N}.sqlite3");
        var accounts = new SqliteAccountStore(file);
        accounts.Initialize();
        string first = accounts.CreatePlayer("first_fixture", "unused-by-this-test").Id;
        string second = accounts.CreatePlayer("second_fixture", "unused-by-this-test").Id;
        var profiles = new ProfileStorageFixture(file);
        profiles.Initialize();

        var created = await Task.WhenAll(Task.Run(() => profiles.Create(first, 1, "An")),
                                         Task.Run(() => profiles.Create(first, 1, "An")));
        Assert.Equal(created[0], created[1]);
        Assert.Null(profiles.Read(second));
        Assert.Equal("name_used", Assert.Throws<GameFault>(() => profiles.Create(second, 2, "AN")).Code);
        Assert.Equal("slot_unavailable", Assert.Throws<GameFault>(() => profiles.SetFormation(first, 2, 1)).Code);
        var saved = profiles.SetFormation(first, 1, created[0].Revision);
        Assert.Equal(2, saved.Revision);
        Assert.Equal(saved, profiles.SetFormation(first, 1, created[0].Revision));
        Assert.Equal("stale_profile", Assert.Throws<GameFault>(() => profiles.SetFormation(first, 1, 100)).Code);
        Assert.Equal(saved, new ProfileStorageFixture(file).Read(first));
    }
}
