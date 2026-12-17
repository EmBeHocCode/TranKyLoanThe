using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed class SqliteWalletReader(SqliteDatabase database,TimeProvider? clock=null,
    SqliteExecutionClock? recovery=null)
{
    public WalletView Read(string accountId)
    {
        using var db = database.Open();
        using var tx=db.BeginTransaction(deferred:recovery?.Enabled!=true);
        recovery?.Settle(db,tx,accountId,(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds());
        using var query = Command(db, tx, """
            SELECT w.currency_id,w.balance FROM characters c
            JOIN wallet_balances w ON w.character_id=c.id WHERE c.account_id=$account
            ORDER BY w.currency_id
            """, ("$account", accountId));
        using var rows = query.ExecuteReader();
        var balances = new Dictionary<string, long>(StringComparer.Ordinal);
        while (rows.Read()) balances.Add(rows.GetString(0), rows.GetInt64(1));
        rows.Close();
        tx.Commit();
        return new WalletView(balances);
    }

}
