using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Persistence;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed record RenameTier(int AttemptsBefore, int GoldCost);
public sealed record RenameSchedule(string Revision, IReadOnlyList<RenameTier> Tiers)
{
    public int? CostFor(int attempts) => Tiers.FirstOrDefault(tier => attempts < tier.AttemptsBefore)?.GoldCost;
}

public sealed class ProfilePolicyCatalog(SqliteDatabase catalog)
{
    public void Initialize(string? policyFile)
    {
        using var db = catalog.Open();
        using var tx = db.BeginTransaction(deferred: false);
        Execute(db, tx, CatalogSql.Read("character-policy.sql"));
        if (policyFile is not null)
        {
            var costs = CurrentConfigRecord.ReadFields(policyFile).GetProperty("name_change_cost").GetString();
            var tiers = ReadTiers(costs);
            var revision = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(tiers)));
            Execute(db, tx, "INSERT OR IGNORE INTO catalog_revisions VALUES($id,'1.4.4199','current_config-1-name_change_cost')",
                ("$id", revision));
            foreach (var tier in tiers)
                Execute(db, tx, "INSERT OR IGNORE INTO character_rename_prices VALUES($id,$attempts,$cost)",
                    ("$id", revision), ("$attempts", tier.AttemptsBefore), ("$cost", tier.GoldCost));
            Execute(db, tx, """
                INSERT INTO active_config VALUES('character_rename',$id)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
                """, ("$id", revision));
        }
        tx.Commit();
    }

    public RenameSchedule? ReadRenameSchedule()
    {
        using var db = catalog.Open();
        using var query = Command(db, null, """
            SELECT p.revision_id,p.attempts_before,p.gold_cost
            FROM active_config a JOIN character_rename_prices p ON p.revision_id=a.revision_id
            WHERE a.feature='character_rename' ORDER BY p.attempts_before
            """);
        using var row = query.ExecuteReader();
        var tiers = new List<RenameTier>();
        string? revision = null;
        while (row.Read())
        {
            revision ??= row.GetString(0);
            tiers.Add(new RenameTier(row.GetInt32(1),row.GetInt32(2)));
        }
        return revision is null ? null : new RenameSchedule(revision,tiers);
    }

    private static List<RenameTier> ReadTiers(string? costs)
    {
        var tiers = new List<RenameTier>();
        var last = 0;
        foreach (var encoded in (costs ?? "").Split(','))
        {
            var pair = encoded.Split('|');
            if (pair.Length != 2 ||
                !int.TryParse(pair[0],NumberStyles.None,CultureInfo.InvariantCulture,out int before) || before <= last ||
                !int.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out int price))
                throw new InvalidDataException("Invalid rename cost tiers.");
            tiers.Add(new RenameTier(before,price));
            last = before;
        }
        return tiers;
    }
}
