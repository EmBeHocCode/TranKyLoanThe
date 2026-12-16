using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public static class CharacterMigration
{
    public static void Apply(SqliteDatabase database)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        Execute(db, tx, SqlMigration.Read("001-character-version.sql"));

        using var readVersion = Command(db, tx, "SELECT version FROM local_dev_schema WHERE id=1");
        long version = (long)readVersion.ExecuteScalar()!;
        if (version is < 0 or > 4)
            throw new InvalidOperationException("Unsupported Local Dev character schema.");

        // Version zero may be empty or an early Dev profile with only the basic fields.
        if (version == 0)
        {
            Execute(db, tx, SqlMigration.Read("002-character-legacy.sql"));
        }

        if (version < 2)
        {
            Execute(db, tx, SqlMigration.Read("003-character-normalized.sql"));
        }

        if (version < 3)
        {
            Execute(db, tx, SqlMigration.Read("004-character-rename.sql"));
        }

        if (version < 4)
        {
            Execute(db, tx, SqlMigration.Read("005-character-head-frames.sql"));
        }

        Execute(db, tx, SqlMigration.Read("006-owned-assets.sql"));
        using var assets = Command(db, tx, "SELECT version FROM asset_schema WHERE id=1");
        if (assets.ExecuteScalar() is not 1L)
            throw new InvalidOperationException("Unsupported asset schema.");
        Execute(db, tx, SqlMigration.Read("007-bag-expansion.sql"));
        Execute(db, tx, SqlMigration.Read("008-hero-evolution.sql"));
        Execute(db, tx, SqlMigration.Read("009-hero-levels.sql"));
        Execute(db, tx, SqlMigration.Read("010-equipment-reinforcement.sql"));
        Execute(db, tx, SqlMigration.Read("011-equipment-refinement.sql"));
        Execute(db, tx, SqlMigration.Read("012-inventory-timing.sql"));
        Execute(db, tx, SqlMigration.Read("013-campaign.sql"));
        Execute(db, tx, SqlMigration.Read("014-campaign-victories.sql"));
        Execute(db, tx, SqlMigration.Read("015-campaign-replays.sql"));
        Execute(db, tx, SqlMigration.Read("016-campaign-daily-windows.sql"));
        tx.Commit();
    }
}
