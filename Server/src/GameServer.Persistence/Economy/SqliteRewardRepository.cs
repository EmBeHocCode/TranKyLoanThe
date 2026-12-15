using System.Globalization;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqliteRewardRepository(SqliteDatabase database)
{
    public bool Commit(long characterId, RewardOrigin origin, IReadOnlyList<CurrencyCredit> balances,
        IReadOnlyList<ItemStack> items, string hash)
    {
        (string, object?)[] key =
            [("$id", characterId), ("$kind", origin.Kind), ("$key", origin.Key), ("$period", origin.Period)];
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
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

        Execute(db, tx, """
            INSERT INTO reward_grants VALUES($id,$kind,$key,$period,$hash,$now)
            """, [..key, ("$hash", hash), ("$now", DateTimeOffset.UtcNow.ToUnixTimeSeconds())]);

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

        tx.Commit();
        return true;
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


public sealed record CurrencyCredit(string Currency, long Amount);
public sealed record RewardBundle(IReadOnlyList<CurrencyCredit> Currencies, IReadOnlyList<ItemStack> Items);
public sealed record RewardOrigin(string Kind, string Key, string Period);
