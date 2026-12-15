using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

internal sealed class ProfileStorageFixture(string path)
{
    private readonly SqliteDatabase database = new(path);
    private readonly ConfigCatalog catalog = new(path + ".catalog.sqlite3");
    private SqliteCharacterRepository Repository => new(database);

    public void Initialize()
    {
        catalog.Initialize(null);
        CharacterMigration.Apply(database);
    }

    public LocalProfile? Read(string accountId) => new CharacterService(Repository, catalog).Read(accountId);
    public LocalProfile Create(string accountId, int template, string name) =>
        new CharacterService(Repository, catalog).Create(accountId, template, name);
    public LocalProfile SetFormation(string accountId, int slot, long revision, long? heroId = null) =>
        new FormationService(Repository).PlaceStarter(accountId, slot, revision, heroId);
    public RosterView ReadRoster(string accountId) => new HeroRoster(Repository).Read(accountId);
}

internal sealed class EconomyStorageFixture(string path)
{
    private readonly SqliteDatabase database = new(path);

    public WalletView Wallet(string accountId) => new SqliteWalletReader(database).Read(accountId);
    public InventoryView Inventory(string accountId) => new SqliteInventoryReader(database).Read(accountId);
    public bool Grant(long characterId, RewardOrigin origin, RewardBundle reward) =>
        new RewardSettlement(new SqliteRewardRepository(database)).Grant(characterId, origin, reward);
}
