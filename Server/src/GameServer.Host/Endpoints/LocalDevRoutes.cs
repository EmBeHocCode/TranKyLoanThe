using System.Security.Claims;
using TranKyLoanThe.GameServer.Protocol;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Campaign;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Equipment;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Modules.Inventory;
using TranKyLoanThe.GameServer.Modules.Recruitment;
using TranKyLoanThe.GameServer.Modules.Shop;
using TranKyLoanThe.GameServer.Persistence;

namespace TranKyLoanThe.GameServer.Host;

internal static class LocalDevRoutes
{
    public static void MapLocalProfiles(this WebApplication app)
    {
        // The deployed catalog is immutable for the lifetime of this host. Never
        // introduce a second database read after a successful player mutation.
        var wardrobe=app.Services.GetRequiredService<Wardrobe>();
        LocalProfile ForClient(LocalProfile profile) => wardrobe.ForClient(profile);
        var api = app.MapGroup("/api/local-dev/v1").RequireAuthorization();
        var executionOffer=app.Services.GetService<GoldShopPricing>()?.Information;
        api.MapGet("/shop/execution", () => executionOffer==null
            ? Results.Json(new {error="shop_unverified"},statusCode:StatusCodes.Status503ServiceUnavailable)
            : Results.Ok(executionOffer));
        api.MapGet("/recruitment", (ClaimsPrincipal user, RecruitmentService service) =>
            Results.Ok(service.Read(UserId(user))));
        api.MapGet("/campaign", (ClaimsPrincipal user, CampaignService service) =>
            Results.Ok(service.Read(UserId(user))));
        api.MapGet("/campaign/opponents/{stageId:int}", (int stageId,ClaimsPrincipal user, CampaignService service) =>
            Results.Ok(service.Opponents(UserId(user),stageId)));
        // Deployment is a server-side preflight. It exposes only the reviewed
        // roster, placement and catalog revisions needed by the client to
        // prepare a fight. It does not accept a client verdict or settle a
        // battle, so missing wave stats remain an explicit blocker.
        api.MapGet("/campaign/deployment/{stageId:int}", (int stageId,ClaimsPrincipal user, CampaignService service) =>
            Results.Ok(service.PrepareDeployment(UserId(user),stageId)));
        api.MapGet("/campaign/replays/{battleId:guid}", (Guid battleId,ClaimsPrincipal user,CampaignService service) =>
            Results.Ok(service.Replay(UserId(user),battleId)));
        api.MapGet("/campaign/victories/{stageId:int}", (int stageId,ClaimsPrincipal user, CampaignService service) =>
            Results.Ok(service.History(UserId(user),stageId)));
        api.MapPost("/campaign/claim", (ClaimCampaign request, ClaimsPrincipal user, CampaignService service) =>
            Results.Ok(service.Claim(UserId(user),request)));
        api.MapGet("/growth", (ClaimsPrincipal user, GrowthRewards service) =>
            Results.Ok(service.Read(UserId(user))));
        api.MapPost("/growth/claim", (ClaimGrowth request, ClaimsPrincipal user, GrowthRewards service) =>
            Results.Ok(service.Claim(UserId(user),request)));
        api.MapGet("/profile", (ClaimsPrincipal user, ExecutionRecovery store) =>
            store.Read(UserId(user)) is { } profile ? Results.Ok(ForClient(profile)) : Results.Ok(new { status = "missing" }));
        api.MapPost("/profile/execution", (ClaimsPrincipal user, ExecutionRecovery service) =>
            Results.Ok(ForClient(service.Recover(UserId(user)))));
        api.MapPost("/profile", (CreateLocalProfile request, ClaimsPrincipal user, CharacterService store) =>
            Results.Ok(ForClient(store.Create(UserId(user), request.TemplateId, request.Name))));
        api.MapPut("/profile/name", (RenameLocalCharacter request, ClaimsPrincipal user, CharacterRename service) =>
            Results.Ok(ForClient(service.Apply(UserId(user), request.Name, request.Revision))));
        api.MapPut("/profile/fashion", (ChangeFashion request, ClaimsPrincipal user) =>
            Results.Ok(wardrobe.Select(UserId(user),request)));
        api.MapGet("/profile/fashion/strength", (int fashionId, ClaimsPrincipal user, FashionStrength service) =>
            Results.Ok(service.Quote(UserId(user),fashionId)));
        api.MapPost("/profile/fashion/strength", (StrengthenFashion request, ClaimsPrincipal user, FashionStrength service) =>
            Results.Ok(service.Apply(UserId(user),request)));
        api.MapPut("/profile/bright-book", (ChangeBookSlot request, ClaimsPrincipal user) =>
            Results.Ok(wardrobe.ChangeBook(UserId(user),request)));
        api.MapPut("/profile/head-frame", (ChangeHeadFrame request, ClaimsPrincipal user, CharacterService service) =>
            Results.Ok(ForClient(service.SetHeadFrame(UserId(user), request))));
        api.MapPut("/formation", (UpdateLocalFormation request, ClaimsPrincipal user, FormationService store) =>
            Results.Ok(ForClient(store.PlaceStarter(UserId(user), request.Slot, request.Revision, request.HeroId))));
        api.MapGet("/formation/slots", (ClaimsPrincipal user, FormationService store) =>
            Results.Ok(store.ReadMainSlots(UserId(user))));
        api.MapGet("/formation/snapshot", (ClaimsPrincipal user, FormationService store) =>
            Results.Ok(store.ReadSnapshot(UserId(user))));
        api.MapPost("/formation/lineup", (SaveBattleLineup request, ClaimsPrincipal user, FormationService store) =>
            Results.Ok(store.Arrange(UserId(user),request)));
        api.MapPost("/formation/remove", (RemoveFromFormation request, ClaimsPrincipal user, FormationService store) =>
            Results.Ok(store.Remove(UserId(user),request)));
        api.MapGet("/inventory/owned", (ClaimsPrincipal user, AssetInventory store) =>
            Results.Ok(store.Read(UserId(user))));
        api.MapPost("/inventory/expand", (ExpandBag request, ClaimsPrincipal user, AssetInventory store) =>
            Results.Ok(store.Expand(UserId(user),request)));
        api.MapPost("/inventory/compose", (ComposeFragments request, ClaimsPrincipal user, AssetInventory store) =>
            Results.Ok(store.Compose(UserId(user),request)));
        api.MapPost("/inventory/use", (UseDirectItem request, ClaimsPrincipal user, AssetInventory store) =>
            Results.Ok(store.Use(UserId(user),request)));
        api.MapPost("/inventory/sell", (SellItems request, ClaimsPrincipal user, AssetInventory store) =>
            Results.Ok(store.Sell(UserId(user),request)));
        api.MapPost("/inventory/open-boxes", (OpenBoxes request, ClaimsPrincipal user, AssetInventory store) =>
            Results.Ok(store.Open(UserId(user),request)));
        api.MapGet("/equipment/refinement", (long equipmentId, ClaimsPrincipal user, EquipmentService service) =>
            Results.Ok(service.Refinement(UserId(user),equipmentId)));
        api.MapPost("/equipment/refinement", (RefineEquipment request, ClaimsPrincipal user, EquipmentService service) =>
            Results.Ok(service.Refine(UserId(user),request)));
        api.MapGet("/equipment/reinforcement", (long equipmentId, ClaimsPrincipal user, EquipmentService service) =>
            Results.Ok(service.Quote(UserId(user),equipmentId)));
        api.MapPost("/equipment/reinforcement", (ReinforceEquipment request, ClaimsPrincipal user, EquipmentService service) =>
            Results.Ok(service.Reinforce(UserId(user),request)));
        api.MapPost("/equipment/change", (ChangeEquipment request, ClaimsPrincipal user, EquipmentService service) =>
            Results.Ok(service.Change(UserId(user),request)));
        api.MapPut("/formation/slots/{slot:int}", (int slot, PlaceFormationHero request, ClaimsPrincipal user, FormationService store) =>
            Results.Ok(store.PlaceHero(UserId(user), slot, request.HeroId, request.Revision, request.ExpectedHeroId, request.ConfigRevision)));
        api.MapPost("/formation/swap", (SwapFormationHeroes request, ClaimsPrincipal user, FormationService store) =>
            Results.Ok(store.Swap(UserId(user), request)));
        api.MapGet("/roster", (ClaimsPrincipal user, HeroRoster store) => Results.Ok(store.Read(UserId(user))));
        api.MapGet("/roster/materials", (long heroId, ClaimsPrincipal user, HeroProgression service) =>
            Results.Ok(service.Materials(UserId(user),heroId)));
        api.MapGet("/roster/level-check", (long heroId, ClaimsPrincipal user, HeroProgression service) =>
            Results.Ok(service.Check(UserId(user),heroId)));
        api.MapPost("/roster/level-up", (LevelHero request, ClaimsPrincipal user, HeroProgression service) =>
            Results.Ok(service.LevelUp(UserId(user),request)));
        api.MapGet("/roster/evolution", (long heroId, ClaimsPrincipal user, HeroEvolution service) =>
            Results.Ok(service.Quote(UserId(user),heroId)));
        api.MapPost("/roster/evolution", (EvolveHero request, ClaimsPrincipal user, HeroEvolution service) =>
            Results.Ok(service.Evolve(UserId(user),request)));
        api.MapGet("/inventory", (ClaimsPrincipal user, SqliteInventoryReader store) => Results.Ok(store.Read(UserId(user))));
        api.MapGet("/inventory/bag", (ClaimsPrincipal user, ItemBag bag) => Results.Ok(bag.Read(UserId(user))));
        api.MapGet("/wallet", (ClaimsPrincipal user, SqliteWalletReader store) => Results.Ok(store.Read(UserId(user))));
        api.MapGet("/config/unlocks/{nodeId:int}", (int nodeId, ConfigCatalog catalog) =>
            catalog.FindUnlock(nodeId) is { } rule ? Results.Ok(rule) : Results.NotFound());
    }

    private static string UserId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
