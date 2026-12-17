using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqliteRewardRepository(SqliteDatabase database, TimeProvider? clock=null)
{
    public (long Id,int Level,long Revision,HashSet<int> Claimed,HashSet<int> Frames) GrowthState(string account)
    {
        using var db=database.Open();
        using var query=Command(db,null,"""
            SELECT c.id,c.level,c.revision,g.source_key,
                (SELECT group_concat(frame_id) FROM character_head_frames WHERE character_id=c.id)
            FROM characters c
            LEFT JOIN reward_grants g ON g.character_id=c.id AND g.source_kind='grow_up' AND g.period_key='once'
            WHERE c.account_id=$account
            """,("$account",account));
        using var rows=query.ExecuteReader();
        if (!rows.Read()) throw new GameFault(404,"missing_character");
        var frames=rows.IsDBNull(4) ? new HashSet<int>() :
            rows.GetString(4).Split(',').Select(s=>int.Parse(s,CultureInfo.InvariantCulture)).ToHashSet();
        var owner=(rows.GetInt64(0),rows.GetInt32(1),rows.GetInt64(2),new HashSet<int>(),frames);
        do
        {
            if (!rows.IsDBNull(3)) owner.Item4.Add(int.Parse(rows.GetString(3),CultureInfo.InvariantCulture));
        } while (rows.Read());
        return owner;
    }

    public bool Commit(long characterId, RewardOrigin origin, IReadOnlyList<CurrencyCredit> balances,
        IReadOnlyList<ItemStack> items, string hash, IReadOnlyList<OwnedCredit>? assets = null,
        RewardCondition? condition = null, IReadOnlyList<WardrobeCredit>? wardrobe = null)
    {
        (string, object?)[] key =
            [("$id", characterId), ("$kind", origin.Kind), ("$key", origin.Key), ("$period", origin.Period)];
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        if (condition!=null)
        {
            using var owner=Command(db,tx,"""
                SELECT level,revision FROM characters WHERE id=$id AND account_id=$account
                """,("$id",characterId),("$account",condition.Account));
            using var row=owner.ExecuteReader();
            if (!row.Read()) throw new GameFault(404,"missing_character");
            if (row.GetInt32(0)<condition.MinimumLevel) throw new GameFault(409,"level_locked");
            if (row.GetInt64(1)!=condition.Revision) throw new GameFault(409,"stale_profile");
        }
        using var existing = Command(db, tx, """
            SELECT payload_hash FROM reward_grants WHERE character_id=$id AND source_kind=$kind
            AND source_key=$key AND period_key=$period
            """, key);
        if (existing.ExecuteScalar() is string recorded)
        {
            if (recorded != hash) throw new GameFault(409, "reward_payload_conflict");
            tx.Commit();
            return false;
        }

        var now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        Credit(db,tx,characterId,key,hash,balances,items,now);
        CreditWardrobe(db,tx,characterId,key,wardrobe,now);

        if (assets is { Count: > 0 })
        {
            var request = "grant-" + Guid.NewGuid().ToString("N");
            Execute(db,tx,"INSERT INTO asset_receipts VALUES($id,$request,$hash,'grant',$hash,$source,$now)",
                ("$id",characterId), ("$request",request), ("$hash",hash),
                ("$source",System.Text.Json.JsonSerializer.Serialize(origin)), ("$now",DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            foreach (var group in assets.Where(a => a.Kind!="frame").GroupBy(a => a.Kind))
                SqliteAssetRepository.RequireSpace(db,tx,characterId,group.Key,group.Sum(a => a.Count));
            foreach (var asset in assets)
            for (var i=0; i<asset.Count; i++)
            {
                long instance;
                if (asset.Kind == "frame")
                {
                    using var grant = Command(db,tx,"INSERT OR IGNORE INTO character_head_frames VALUES($id,$frame,0)",
                        ("$id",characterId), ("$frame",asset.TemplateId));
                    if (grant.ExecuteNonQuery()!=1) throw new GameFault(409,"frame_already_owned");
                    instance = asset.TemplateId;
                }
                else instance = SqliteAssetRepository.CreateInstance(db,tx,characterId,asset.Kind,asset.TemplateId,
                    asset.PrototypeId,asset.InitialLevel);
                Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,$kind,$tid,$instance,1)",
                    ("$id",characterId), ("$key",request), ("$kind",asset.Kind), ("$tid",asset.TemplateId), ("$instance",instance));
            }
        }
        if (condition!=null || wardrobe is {Count:>0} || assets is {Count:>0} || items.Any(i=>i.TrackAcquisition || i.ExpireTime!=null))
            Execute(db,tx,"UPDATE characters SET revision=revision+1 WHERE id=$id", ("$id",characterId));
        tx.Commit();
        return true;
    }

    internal static void CreditWardrobe(SqliteConnection db,SqliteTransaction tx,long characterId,
        (string,object?)[] key,IReadOnlyList<WardrobeCredit>? wardrobe,long now)
    {
        foreach (var right in wardrobe??[])
        {
            // Never convert a duplicate without a verified conversion rule.
            using var prior=Command(db,tx,"""
                SELECT 1 FROM wardrobe_grants WHERE character_id=$id AND fashion_id=$fid
                    AND (expires_at IS NULL OR expires_at>=$now)
                """,("$id",characterId),("$fid",right.FashionId),("$now",now));
            if (prior.ExecuteScalar()!=null) throw new GameFault(409,"fashion_already_owned");
            Execute(db,tx,"""
                INSERT INTO wardrobe_grants(character_id,fashion_id,source_kind,source_key,period_key,
                    catalog_revision,acquired_at,expires_at)
                VALUES($id,$fid,$kind,$key,$period,$catalog,$now,$expiry)
                """,[..key,("$fid",right.FashionId),("$catalog",right.CatalogRevision),("$now",now),
                    ("$expiry",right.Seconds==0 ? null : checked(now+right.Seconds))]);
        }
    }

    internal static void Credit(SqliteConnection db,SqliteTransaction tx,long characterId,
        (string,object?)[] key,string hash,IReadOnlyList<CurrencyCredit> balances,IReadOnlyList<ItemStack> items,long now)
    {
        Execute(db, tx, """
            INSERT INTO reward_grants VALUES($id,$kind,$key,$period,$hash,$now)
            """, [..key, ("$hash", hash), ("$now", now)]);

        try
        {
            foreach (var entry in balances)
            {
                using var post = Command(db, tx, """
                    UPDATE wallet_balances SET balance=balance+$amount
                    WHERE character_id=$id AND currency_id=$currency RETURNING balance
                    """, ("$id", characterId), ("$currency", entry.Currency), ("$amount", entry.Amount));
                var newBalance = (long)(post.ExecuteScalar() ?? throw new InvalidOperationException("Missing currency wallet."));
                AppendLedger(db, tx, key, "currency", entry.Currency, entry.Amount, newBalance);
            }

            foreach (var item in items)
            {
                if (item.TrackAcquisition || item.ExpireTime!=null)
                {
                    if (item.ExpireTime<now) throw new GameFault(409,"item_expired");
                    Execute(db,tx,"""
                        INSERT INTO inventory_lots(character_id,item_template_id,quantity,acquired_at,expires_at,
                            source_kind,source_key,period_key) VALUES($id,$item,$quantity,$now,$end,$kind,$key,$period)
                        """,[..key,("$item",item.TemplateId),("$quantity",item.Quantity),("$now",now),("$end",item.ExpireTime)]);
                    // result_balance is scoped to the lot identified by the grant key.
                    AppendLedger(db,tx,key,"item",item.TemplateId.ToString(CultureInfo.InvariantCulture),item.Quantity,item.Quantity);
                    continue;
                }
                using var post = Command(db, tx, """
                    INSERT INTO inventory_stacks VALUES($id,$item,$quantity)
                    ON CONFLICT(character_id,item_template_id) DO UPDATE
                    SET quantity=quantity+excluded.quantity RETURNING quantity
                    """, ("$id", characterId), ("$item", item.TemplateId), ("$quantity", item.Quantity));
                AppendLedger(db, tx, key, "item", item.TemplateId.ToString(CultureInfo.InvariantCulture),
                    item.Quantity, (long)post.ExecuteScalar()!);
            }
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 275)
        {
            throw new GameFault(409, "balance_limit");
        }
    }

    private static void AppendLedger(SqliteConnection db, SqliteTransaction tx, (string, object?)[] key,
        string type, string asset, long delta, long after)
    {
        Execute(db, tx, """
            INSERT INTO economy_entries(character_id,source_kind,source_key,period_key,asset_type,asset_id,delta,result_balance)
            VALUES($id,$kind,$key,$period,$type,$asset,$delta,$after)
            """, [..key, ("$type", type), ("$asset", asset), ("$delta", delta), ("$after", after)]);
    }
}


public sealed record WardrobeCredit(int FashionId,int Seconds,string CatalogRevision);
public sealed record CurrencyCredit(string Currency, long Amount);
public sealed record OwnedCredit(string Kind, int TemplateId, int Count, int? PrototypeId = null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? InitialLevel=null);
public sealed record RewardBundle(IReadOnlyList<CurrencyCredit> Currencies, IReadOnlyList<ItemStack> Items,
    IReadOnlyList<OwnedCredit>? Assets = null, IReadOnlyList<int>? FashionIds=null);
public sealed record RewardOrigin(string Kind, string Key, string Period);
public sealed record RewardCondition(string Account, long Revision, int MinimumLevel);
