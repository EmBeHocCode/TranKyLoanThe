using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public static class CharacterMigration
{
    // Standalone restores are tied to a single package. Local Dev upgrades
    // continue to use Apply, including the additive migrations under V4.
    public static void VerifyStandalone(string path,string revisions)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(revisions));
        var expected=doc.RootElement;
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource=path,Mode=SqliteOpenMode.ReadOnly,Pooling=false
        }.ToString());
        db.Open();
        using var tx=db.BeginTransaction(deferred:true);
        using var query=Command(db,tx,"""
            SELECT type,name,tbl_name,coalesce(sql,'') FROM sqlite_master
            WHERE name NOT GLOB 'sqlite_*' ORDER BY type,name
            """);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using (var rows=query.ExecuteReader())
            while (rows.Read())
                for (int i=0;i<4;i++) hash.AppendData(Encoding.UTF8.GetBytes(rows.GetString(i)+"\0"));
        using var player=Command(db,tx,"SELECT version FROM local_dev_schema WHERE id=1");
        using var account=Command(db,tx,"PRAGMA user_version");
        using var asset=Command(db,tx,"SELECT version FROM asset_schema WHERE id=1");
        if (Convert.ToHexStringLower(hash.GetHashAndReset())!=expected.GetProperty("playerSchemaSha256").GetString()
            || !Equals(player.ExecuteScalar(),expected.GetProperty("playerSchema").GetInt64())
            || !Equals(account.ExecuteScalar(),expected.GetProperty("accountSchema").GetInt64())
            || !Equals(asset.ExecuteScalar(),expected.GetProperty("assetSchema").GetInt64()))
            throw new InvalidDataException("Player schema differs from the release. Restore the matching database pair.");
        tx.Commit();
    }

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
        Execute(db, tx, SqlMigration.Read("017-recruitment-counters.sql"));
        Execute(db, tx, SqlMigration.Read("018-character-wardrobe.sql"));
        Execute(db, tx, SqlMigration.Read("019-bright-book.sql"));
        Execute(db, tx, SqlMigration.Read("020-bright-book-changes.sql"));
        Execute(db, tx, SqlMigration.Read("021-execution-clock.sql"));
        tx.Commit();
    }
}
