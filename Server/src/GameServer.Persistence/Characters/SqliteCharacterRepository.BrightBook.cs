using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteCharacterRepository
{
    public LocalProfile ChangeBookSlot(string accountId,ChangeBookSlot request,int requiredLevel,
        Func<LocalProfile,LocalProfile> project,Func<LocalProfile,BrightBookSlot[]> change)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:false);
        LocalProfile Snapshot()
        {
            var profile=this.Snapshot(db,tx,accountId) ?? throw new GameFault(404,"missing_character");
            if (profile.Level<requiredLevel) throw new GameFault(409,"level_locked");
            var result=project(profile);
            if (result.Wardrobe?.BrightBook==null || result.Wardrobe.BrightBookEffects?.Revision!=request.CatalogRevision)
                throw new GameFault(409,"bright_book_unavailable");
            return result;
        }
        var current=Snapshot();
        var args=new (string,object?)[]{
            ("$id",current.Uid),("$rev",request.Revision),("$page",request.BookId),("$slot",request.SlotId),
            ("$source",request.SourceSlotId),("$fashion",request.FashionId),("$catalog",request.CatalogRevision),
            ("$now",(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds())};
        if (current.Revision!=request.Revision)
        {
            using var retry=Command(db,tx,"""
                SELECT 1 FROM bright_book_changes WHERE character_id=$id AND from_revision=$rev
                 AND book_id=$page AND slot_id=$slot AND source_slot_id=$source
                 AND fashion_id=$fashion AND catalog_revision=$catalog
                """,args);
            if (current.Revision-1!=request.Revision || retry.ExecuteScalar()==null)
                throw new GameFault(409,"stale_profile");
            tx.Commit();
            return current;
        }
        var replacements=change(current);
        Execute(db,tx,"""
            DELETE FROM bright_book_slots WHERE character_id=$id AND book_id=$page AND slot_id IN ($slot,$source);
            INSERT INTO bright_book_changes(character_id,from_revision,book_id,slot_id,fashion_id,source_slot_id,catalog_revision,changed_at)
                VALUES($id,$rev,$page,$slot,$fashion,$source,$catalog,$now);
            UPDATE characters SET revision=revision+1 WHERE id=$id AND revision=$rev;
            """,args);
        foreach (var slot in replacements)
        {
            using var place=Command(db,tx,"""
                INSERT INTO bright_book_slots(character_id,book_id,slot_id,fashion_id,source_kind,source_key,period_key)
                SELECT character_id,$page,$slot,fashion_id,source_kind,source_key,period_key FROM wardrobe_grants
                 WHERE character_id=$id AND fashion_id=$fashion AND expires_at IS NULL AND equipped_attribute=0
                """,("$id",current.Uid),("$page",slot.BookId),("$slot",slot.SlotId),("$fashion",slot.FashionId));
            if (place.ExecuteNonQuery()!=1) throw new GameFault(409,"fashion_unavailable");
        }
        var result=Snapshot();
        if (result.Revision!=current.Revision+1) throw new GameFault(409,"stale_profile");
        tx.Commit();
        return result;
    }
}
