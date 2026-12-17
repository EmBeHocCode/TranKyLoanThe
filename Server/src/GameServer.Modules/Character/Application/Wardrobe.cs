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
    private readonly BrightBookPolicy? rules=assets.BrightBook();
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
        // Read placements in the profile transaction. No grant, activation or combat
        // modifier can originate from a client-side selection or an empty list.
        BrightBookSlot[]? book=null;
        BookEffects? effects=null;
        if (rules!=null && rules.WardrobeRevision==policy.Revision &&
            schedule.RequiredLevel(186) is int bookLevel && profile.Level>=bookLevel &&
            !profile.FashionRights.Any(r=>r.Placement!=null && (r.Attribute || r.ExpiresAt!=null ||
                r.Placement.FashionId!=r.FashionId)))
        {
            var placed=live.Where(r=>r.Placement!=null).Select(r=>r.Placement!)
                .OrderBy(x=>x.BookId).ThenBy(x=>x.SlotId).ToArray();
            effects=BrightBook.Evaluate(rules,builtIn.Sex,placed);
            if (effects!=null) book=placed;
        }
        return result with {Wardrobe=new(policy.Revision,now,visual,attr,policy.StrengthLimit(profile.Level),live)
            {BrightBook=book,BrightBookEffects=effects}};
    }

    public LocalProfile ChangeBook(string accountId,ChangeBookSlot request)
    {
        if (request.BookId<1 || request.SlotId<1 || request.Revision<1 || request.FashionId<0 ||
            request.SourceSlotId<0 || request.SourceSlotId==request.SlotId ||
            request.FashionId!=0 && request.SourceSlotId!=0)
            throw new GameFault(400,"invalid_book_change");
        if (policy==null || rules==null || schedule?.RequiredLevel(67) is not int wardrobeLevel ||
            schedule.RequiredLevel(186) is not int bookLevel || rules.WardrobeRevision!=policy.Revision)
            throw new GameFault(409,"bright_book_unavailable");
        if (request.CatalogRevision!=rules.Revision) throw new GameFault(409,"stale_bright_book");
        BookCell Slot(int id)
        {
            if (!rules.Cells.TryGetValue(id,out var cell) || cell.BookId!=request.BookId || cell.Links.Length!=0)
                throw new GameFault(400,"invalid_book_slot");
            return cell;
        }
        var target=Slot(request.SlotId);
        if (request.SourceSlotId!=0 && Slot(request.SourceSlotId).Quality!=target.Quality)
            throw new GameFault(409,"book_quality_mismatch");

        BrightBookSlot[] Change(LocalProfile current)
        {
            var wardrobe=current.Wardrobe!;
            var slots=wardrobe.BrightBook!;
            var old=slots.SingleOrDefault(x=>x.SlotId==target.Id);
            if (request.SourceSlotId!=0)
            {
                var source=slots.SingleOrDefault(x=>x.SlotId==request.SourceSlotId)
                    ?? throw new GameFault(409,"book_slot_empty");
                var moved=source with {SlotId=target.Id};
                return old==null ? [moved] : [moved,old with {SlotId=request.SourceSlotId}];
            }
            if (request.FashionId==0)
            {
                if (old==null) throw new GameFault(409,"book_slot_empty");
                return [];
            }
            var right=wardrobe.Owned.SingleOrDefault(x=>x.FashionId==request.FashionId);
            if (right==null || right.ExpiresAt!=null || right.Attribute || right.FashionId==wardrobe.AttributeId)
                throw new GameFault(409,"fashion_unavailable");
            if (right.Placement!=null) throw new GameFault(409,"fashion_already_placed");
            if (rules.Qualities[right.FashionId]!=target.Quality) throw new GameFault(409,"book_quality_mismatch");
            return [new(target.BookId,target.Id,right.FashionId)];
        }
        return repository.ChangeBookSlot(accountId,request,Math.Max(wardrobeLevel,bookLevel),ForClient,Change);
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
