using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

internal static class AccountMigration
{
    private const int SchemaVersion = 2;
    public static void Apply(SqliteDatabase database, string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        using var db = database.Open();
        using (var journal = Command(db, null, "PRAGMA journal_mode = WAL"))
            journal.ExecuteScalar();

        using var transaction = db.BeginTransaction(deferred: false);
        using var schemaVersion = Command(db, transaction, "PRAGMA user_version");
        long version = (long)schemaVersion.ExecuteScalar()!;
        if (version == SchemaVersion)
        {
            transaction.Commit();
            return;
        }
        if (version is < 0 or > SchemaVersion)
            throw new InvalidOperationException("Unsupported game database version.");
        if (version == 0) Execute(db, transaction, SqlMigration.Read("001-account-initial.sql"));

        Execute(db, transaction, SqlMigration.Read("002-account-profile.sql"));
        transaction.Commit();
    }

}
