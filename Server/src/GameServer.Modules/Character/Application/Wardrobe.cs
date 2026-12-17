using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Character;

// The same player read supplies rights and revision. Only the immutable template
// policy is cached. An expired selection falls back independently in each slot.
public sealed class Wardrobe(SqliteCharacterRepository repository, AssetCatalog assets,
    ConfigCatalog config,TimeProvider? clock=null)
{
    private readonly WardrobePolicy? policy=assets.Wardrobe();
    private readonly IReadOnlyDictionary<int,DefaultAppearance> defaults=assets.DefaultAppearances();
    private readonly LevelUnlockSchedule? schedule=config.LevelSchedule();

    // The same check runs on the read projection and inside the write transaction.
    // A different grant revision requires reconciliation, never a silent conversion.
    private bool MatchesCatalog(FashionRight[] live) => policy!=null &&
        live.DistinctBy(r=>r.FashionId).Count()==live.Length &&
        live.All(r=>r.GrantRevision==policy.Revision && policy.Outfits.TryGetValue(r.FashionId,out var rule) &&
            !rule.BuiltIn && (rule.Seconds==0 ? r.ExpiresAt==null : r.ExpiresAt-r.AcquiredAt==rule.Seconds));

    public LocalProfile ForClient(LocalProfile profile)
    {
        var builtIn=defaults.GetValueOrDefault(profile.TemplateId);
        var result=profile with {LevelUnlocks=schedule?.ForLevel(profile.Level),DefaultAppearance=builtIn,Wardrobe=null};
        if (policy==null || builtIn==null || policy.DefaultRevision!=builtIn.Revision ||
            schedule?.RequiredLevel(67) is not int required || profile.Level<required) return result;
        var now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        var live=profile.FashionRights.Where(r=>r.ExpiresAt is null || now<=r.ExpiresAt).ToArray();
        if (!MatchesCatalog(live)) return result;
        var visual=live.SingleOrDefault(r=>r.Visual)?.FashionId??builtIn.FashionId;
        var attr=live.SingleOrDefault(r=>r.Attribute)?.FashionId??builtIn.FashionId;
        return result with {Wardrobe=new(policy.Revision,now,visual,attr,policy.StrengthLimit(profile.Level),live)};
    }

    public LocalProfile Select(string accountId,ChangeFashion request)
    {
        if (request.FashionId<1 || request.Revision<1 || request.Slot is not ("visual" or "attribute"))
            throw new GameFault(400,"invalid_fashion_selection");
        if (policy==null || schedule?.RequiredLevel(67) is not int required)
            throw new GameFault(409,"wardrobe_unavailable");
        if (request.CatalogRevision!=policy.Revision) throw new GameFault(409,"stale_wardrobe");
        if (!policy.Outfits.ContainsKey(request.FashionId)) throw new GameFault(409,"fashion_unavailable");
        // Changing attribute source also requires Bright Book exclusions and an
        // authoritative recalculation. Never report success on a cosmetic-only update.
        if (request.Slot=="attribute") throw new GameFault(409,"fashion_attributes_unavailable");
        return ForClient(repository.SetVisual(accountId,request,required,defaults,MatchesCatalog));
    }
}
