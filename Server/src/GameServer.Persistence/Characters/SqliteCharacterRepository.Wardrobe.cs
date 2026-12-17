using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteCharacterRepository
{
    private static FashionRight[] ReadRights(string json)
    {
        if (json=="[]") return [];
        using var doc=JsonDocument.Parse(json);
        return doc.RootElement.EnumerateArray().Select(r=>new FashionRight(r[0].GetInt32(),r[1].GetInt32(),
            r[2].ValueKind==JsonValueKind.Null ? null : r[2].GetInt64(),r[3].GetInt32()==1,r[4].GetInt32()==1)
            {
                GrantRevision=r[5].GetString()!,AcquiredAt=r[6].GetInt64(),
                Placement=r[7].ValueKind==JsonValueKind.Null ? null :
                    new BrightBookSlot(r[7].GetInt32(),r[8].GetInt32(),r[0].GetInt32())
            })
            .OrderBy(r=>r.FashionId).ToArray();
    }

    public LocalProfile SetVisual(string accountId,ChangeFashion request,int minimumLevel,
        IReadOnlyDictionary<int,DefaultAppearance> defaults,Func<FashionRight[],bool> matchesCatalog)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:false);
        var current=Snapshot(db,tx,accountId) ?? throw new GameFault(404,"missing_character");
        if (current.Level<minimumLevel) throw new GameFault(409,"level_locked");
        if (!defaults.TryGetValue(current.TemplateId,out var builtIn)) throw new GameFault(409,"appearance_unavailable");
        var now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        var live=current.FashionRights.Where(r=>r.ExpiresAt is null || r.ExpiresAt>=now).ToArray();
        if (!matchesCatalog(live)) throw new GameFault(409,"wardrobe_unavailable");
        var selected=live.SingleOrDefault(r=>r.Visual)?.FashionId??builtIn.FashionId;
        if (request.FashionId!=builtIn.FashionId && !live.Any(r=>r.FashionId==request.FashionId))
            throw new GameFault(409,"fashion_unavailable");
        if (current.Revision!=request.Revision)
        {
            using var retry=Command(db,tx,"""
                SELECT 1 FROM wardrobe_selections WHERE character_id=$id AND from_revision=$rev
                    AND fashion_id=$fid AND catalog_revision=$catalog AND slot='visual'
                """,("$id",current.Uid),("$rev",request.Revision),("$fid",request.FashionId),("$catalog",request.CatalogRevision));
            if (current.Revision-1!=request.Revision || selected!=request.FashionId || retry.ExecuteScalar()==null)
                throw new GameFault(409,"stale_profile");
        }
        else if (selected!=request.FashionId)
        {
            Execute(db,tx,"""
                UPDATE wardrobe_grants SET equipped_visual=0 WHERE character_id=$id AND equipped_visual=1;
                INSERT INTO wardrobe_selections VALUES($id,$rev,'visual',$fid,$catalog,$now);
                UPDATE characters SET revision=revision+1 WHERE id=$id;
                """,("$id",current.Uid),("$rev",request.Revision),("$fid",request.FashionId),
                ("$catalog",request.CatalogRevision),("$now",now));
            if (request.FashionId!=builtIn.FashionId)
            {
                using var update=Command(db,tx,"""
                    UPDATE wardrobe_grants SET equipped_visual=1 WHERE character_id=$id AND fashion_id=$fid
                      AND (expires_at IS NULL OR expires_at>=$now)
                    """,("$id",current.Uid),("$fid",request.FashionId),("$now",now));
                if (update.ExecuteNonQuery()!=1) throw new GameFault(409,"fashion_unavailable");
            }
            current=Snapshot(db,tx,accountId)!;
        }
        tx.Commit();
        return current;
    }
}
