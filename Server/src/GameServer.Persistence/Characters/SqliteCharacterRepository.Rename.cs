using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteCharacterRepository
{
    public LocalProfile Rename(string accountId, string name, long revision, string ruleRevision, Func<int,int?> priceFor)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        var current = Snapshot(db,tx,accountId) ?? throw new GameFault(404, "missing_character");

        if (revision != current.Revision)
        {
            using var command = Command(db,tx, """
                SELECT new_name FROM character_renames WHERE character_id=$id AND from_revision=$revision
                """, ("$id",current.Uid), ("$revision",revision));
            if (current.Name == name && command.ExecuteScalar() is string recordedName && recordedName == name)
            {
                tx.Commit();
                return current;
            }
            throw new GameFault(409, "stale_profile");
        }

        if (current.Name == name) throw new GameFault(409, "same_name");
        int price = priceFor(current.RenameCount) ?? throw new GameFault(409, "rename_limit");

        using var debit = Command(db,tx, """
            UPDATE wallet_balances SET balance=balance-$price
            WHERE character_id=$id AND currency_id='gold' AND balance >= $price RETURNING balance
            """, ("$price",price), ("$id",current.Uid));
        if (debit.ExecuteScalar() is not long balance) throw new GameFault(409, "insufficient_gold");

        try
        {
            Execute(db,tx, """
                UPDATE characters SET name=$name,name_key=$key,revision=revision+1,rename_count=rename_count+1
                WHERE id=$id
                """, ("$name",name), ("$key",name.ToUpperInvariant()), ("$id",current.Uid));
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new GameFault(409, "name_used");
        }

        Execute(db,tx, """
            INSERT INTO character_renames(character_id,from_revision,new_name,gold_cost,gold_after,rule_revision,created_at)
            VALUES($id,$revision,$name,$price,$balance,$rule,$now)
            """, ("$id",current.Uid), ("$revision",revision), ("$name",name), ("$price",price), ("$balance",balance),
            ("$rule",ruleRevision), ("$now",DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        tx.Commit();
        return current with { Name=name, Gold=balance, Revision=revision+1, RenameCount=current.RenameCount+1 };
    }
}
