using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Account;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Campaign;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Modules.Equipment;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Modules.Inventory;
using TranKyLoanThe.GameServer.Modules.Recruitment;
using TranKyLoanThe.GameServer.Modules.Shop;
using TranKyLoanThe.GameServer.Persistence;

namespace TranKyLoanThe.GameServer.Host;

internal readonly record struct HostMode(bool UseLocalDev, bool AllowLan);

internal static class HostBootstrap
{
    public static HostMode Configure(WebApplicationBuilder builder)
    {
        if (builder.Environment.IsEnvironment("Standalone"))
        {
            var root=builder.Environment.ContentRootPath;
            var path=Path.GetFullPath(builder.Configuration["Catalog:Path"]
                ?? throw new InvalidOperationException("Missing release catalog."),root);
            if (!File.Exists(path)) throw new InvalidOperationException("Missing release catalog.");
            new ConfigCatalog(path).VerifyActiveRevisions(Path.Combine(root,"Config/Gameplay/revisions.json"),
                Path.Combine(root,"Database/catalog.sqlite3"));
        }
        bool useLocalDev = builder.Configuration.GetValue<bool>("LocalDev:Enabled");
        bool allowLan = useLocalDev && builder.Configuration.GetValue<bool>("LocalDev:AllowLan");
        if (useLocalDev)
        {
            var reader=builder.Configuration["Catalog:ExecutionRulesPath"];
            var execution=ExecutionRules.Load(reader==null ? null : Path.GetFullPath(reader,builder.Environment.ContentRootPath),
                builder.Configuration["Catalog:ExecutionRulesSha256"]);
            if (execution!=null) builder.Services.AddSingleton(execution);
            var shopReader=builder.Configuration["Catalog:ShopRulesPath"];
            var shopHash=builder.Configuration["Catalog:ShopRulesSha256"];
            if (shopReader!=null || shopHash!=null)
            {
                if (!builder.Environment.IsEnvironment("Testing") || string.IsNullOrWhiteSpace(shopReader)
                    || string.IsNullOrWhiteSpace(shopHash))
                    throw new InvalidDataException("Gold shop requires Testing and a pinned reader.");
                var bytes=File.ReadAllBytes(Path.GetFullPath(shopReader,builder.Environment.ContentRootPath));
                builder.Services.AddSingleton(GoldShopPricing.Load(bytes,shopHash));
            }
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton<SqliteExecutionClock>();
            builder.Services.AddSingleton<ExecutionRecovery>();
            var binding = builder.Configuration["urls"] ?? "http://127.0.0.1:5097";
            if (!Uri.TryCreate(binding, UriKind.Absolute, out var uri) || $"{uri.Scheme}://{uri.Host}:{uri.Port}" != binding
                || !string.IsNullOrEmpty(uri.UserInfo) || !DevNetwork.IsValidBinding(uri, allowLan))
                throw new InvalidOperationException("Local Dev requires IPv4 loopback HTTP or an explicitly enabled private IPv4 HTTPS address.");
            if (string.IsNullOrWhiteSpace(builder.Configuration["Storage:Path"]))
                throw new InvalidOperationException("Local Dev needs a separate test database path.");
            if (allowLan && string.IsNullOrWhiteSpace(builder.Configuration["Kestrel:Certificates:Default:Path"]))
                throw new InvalidOperationException("Local Dev LAN requires a configured TLS certificate.");
            builder.WebHost.UseUrls(binding);
        }
        else if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
            builder.WebHost.UseUrls("http://127.0.0.1:5067");

        var storage = builder.Configuration["Storage:Path"] ?? Path.Combine("data", "game.sqlite3");
        string storagePath = Path.GetFullPath(storage, builder.Environment.ContentRootPath);
        var release=builder.Environment.IsEnvironment("Standalone")
            ? Path.Combine(builder.Environment.ContentRootPath,"Config/Gameplay/revisions.json") : null;
        var verifyAfterCreate=release!=null && !File.Exists(storagePath);
        if (release!=null && !verifyAfterCreate) CharacterMigration.VerifyStandalone(storagePath,release);
        var store = new SqliteAccountStore(storagePath);
        store.Initialize();
        var playerDatabase = new SqliteDatabase(storagePath);
        builder.Services.AddSingleton(playerDatabase);
        builder.Services.AddSingleton(store);
        builder.Services.AddSingleton<AccountService>();
        builder.Services.AddSingleton<IPasswordHashes, AspNetPasswordHashes>();
        if (useLocalDev)
        {
            var catalogPath = Path.GetFullPath(builder.Configuration["Catalog:Path"] ?? storagePath + ".catalog.sqlite3",
                builder.Environment.ContentRootPath);
            if (string.Equals(catalogPath, storagePath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Catalog and player storage require distinct files.");
            var catalog = new ConfigCatalog(catalogPath, builder.Configuration["Catalog:Revision"]);
            catalog.Initialize(builder.Configuration["Catalog:RuntimeConfig"]);
            var profilePolicies = new ProfilePolicyCatalog(new SqliteDatabase(catalogPath));
            var profileRules = builder.Configuration["Catalog:ProfileRulesPath"];
            string? rulesPath = profileRules is null ? null : Path.GetFullPath(profileRules, builder.Environment.ContentRootPath);
            profilePolicies.Initialize(rulesPath);
            var formationPolicies = new FormationPolicyCatalog(new SqliteDatabase(catalogPath));
            formationPolicies.Initialize(rulesPath);
            var assets = new AssetCatalog(new SqliteDatabase(catalogPath));
            assets.Initialize(builder.Configuration["Catalog:AssetDatabaseDirectory"],
                builder.Configuration["Catalog:VerifiedFragmentRules"],builder.Configuration["Catalog:ContentPath"],
                builder.Environment.IsEnvironment("Testing"),builder.Configuration["Catalog:GameplayRulesSha256"]);
            builder.Services.AddSingleton(assets);
            builder.Services.AddSingleton<SqliteAssetRepository>();
            builder.Services.AddSingleton<AssetInventory>();
            builder.Services.AddSingleton<SqliteCampaignReader>();
            builder.Services.AddSingleton<CampaignService>();
            builder.Services.AddSingleton<EquipmentService>();
            CharacterMigration.Apply(playerDatabase);
            if (verifyAfterCreate) CharacterMigration.VerifyStandalone(storagePath,release!);
            if (assets.Bags() is { } bags)
                new SqliteAssetRepository(playerDatabase).InitializeBags(bags);
            builder.Services.AddSingleton(catalog);
            builder.Services.AddSingleton(profilePolicies);
            builder.Services.AddSingleton(formationPolicies);
            builder.Services.AddSingleton<SqliteCharacterRepository>();
            builder.Services.AddSingleton<CharacterService>();
            builder.Services.AddSingleton<Wardrobe>();
            builder.Services.AddSingleton<FashionStrength>();
            builder.Services.AddSingleton<CharacterRename>();
            builder.Services.AddSingleton<HeroRoster>();
            builder.Services.AddSingleton<HeroAttributes>();
            builder.Services.AddSingleton<HeroProgression>();
            builder.Services.AddSingleton<SqliteRecruitmentReader>();
            builder.Services.AddSingleton<RecruitmentService>();
            builder.Services.AddSingleton<HeroEvolution>();
            builder.Services.AddSingleton<FormationService>();
            builder.Services.AddSingleton<SqliteWalletReader>();
            builder.Services.AddSingleton<SqliteInventoryReader>();
            builder.Services.AddSingleton<ItemBag>();
            builder.Services.AddSingleton<SqliteRewardRepository>();
            builder.Services.AddSingleton<RewardSettlement>();
            builder.Services.AddSingleton(sp=>new GrowthRewards(assets,catalog,
                sp.GetRequiredService<SqliteRewardRepository>(),sp.GetRequiredService<RewardSettlement>(),
                builder.Configuration["LocalDev:ServerOpenTime"]));
        }
        if (!useLocalDev) builder.Services.AddSingleton<SqlitePreviewRooms>();
        builder.AddGameNetwork();
        return new HostMode(useLocalDev, allowLan);
    }
}
