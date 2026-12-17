using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Character;

public sealed class FashionStrength(SqliteAssetRepository repository,AssetCatalog assets,ConfigCatalog config)
{
    private readonly WardrobePolicy? wardrobe=assets.Wardrobe();
    private readonly FashionStrengthPolicy? costs=assets.FashionStrength();
    private readonly int? required=config.LevelSchedule()?.RequiredLevel(67);

    private FashionStrengthQuote Evaluate(FashionStrengthInput state,Func<int,long> stock)
    {
        if (wardrobe==null || costs==null || required==null || wardrobe.Revision!=costs.WardrobeRevision ||
            state.WardrobeRevision!=wardrobe.Revision) throw new GameFault(409,"fashion_strength_unavailable");
        if (state.CharacterLevel<required) throw new GameFault(409,"level_locked");
        if (!wardrobe.Outfits.TryGetValue(state.FashionId,out var outfit) || !outfit.CanStrengthen ||
            outfit.Seconds!=0 || outfit.BuiltIn) throw new GameFault(409,"fashion_unavailable");
        int limit=wardrobe.StrengthLimit(state.CharacterLevel);
        if (state.Level<1 || state.Level>costs.Steps.Length+1) throw new GameFault(409,"stale_fashion");
        if (state.Level>=limit)
            return new(state.FashionId,state.Level,limit,state.Revision,costs.Revision,0,0,0,0,state.Copper,"strength_limit");
        var step=costs.Steps[state.Level-1];
        var held=stock(step.ItemId);
        string? reason=state.Attribute ? "fashion_attributes_unavailable" :
            state.Copper<step.Copper ? "insufficient_copper" : held<step.Quantity ? "insufficient_materials" : null;
        return new(state.FashionId,state.Level,limit,state.Revision,costs.Revision,step.ItemId,step.Quantity,held,
            step.Copper,state.Copper,reason);
    }

    public FashionStrengthQuote Quote(string account,int fashionId) =>
        fashionId>0 ? repository.FashionCost(account,fashionId,Evaluate) : throw new GameFault(400,"invalid_fashion");

    public FashionStrengthResult Apply(string account,StrengthenFashion request)
    {
        if (request.FashionId<1 || request.Level<1 || request.ConfigRevision is not {Length:64})
            throw new GameFault(400,"invalid_request");
        return repository.StrengthenFashion(account,request,Evaluate);
    }
}
