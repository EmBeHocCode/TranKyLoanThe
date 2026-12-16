using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Persistence;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed record FormationSlotRule(int Slot, int MinLevel);
public sealed record FormationSchedule(string Revision, IReadOnlyList<FormationSlotRule> Slots);
public sealed record BattlePositionPolicy(string Revision, IReadOnlyDictionary<int,int> Levels)
{
    // FormationData.attack_sep_list is the panel and wire order, not combat initiative.
    public static IReadOnlyList<int> Cells { get; } = Array.AsReadOnly<int>([3,6,9,2,5,8]);
}

public sealed class FormationPolicyCatalog(SqliteDatabase catalog)
{
    public void Initialize(string? configPath)
    {
        using var db = catalog.Open();
        using var tx = db.BeginTransaction(deferred: false);
        Execute(db, tx, CatalogSql.Read("formation-policy.sql"));
        Execute(db, tx, CatalogSql.Read("asset-policy.sql"));
        if (configPath is not null)
        {
            var fields = CurrentConfigRecord.ReadFields(configPath);
            if (fields.TryGetProperty("arrangement",out var deployment))
            {
                // FormationProxy.initAttrConfig uses arrangement, not battle_number_limit.
                // The supported panel has six cells. Other capacities need separate rules.
                if (!fields.TryGetProperty("max_hero",out var cap) || cap.GetString()!="6")
                    throw new InvalidDataException("Expected six combatants for FormationPanel.");
                var positions=new SortedDictionary<int,int>();
                foreach (var item in (deployment.GetString()??"").Split(','))
                {
                    var pair=item.Split('|');
                    if (pair.Length!=2 ||
                        !int.TryParse(pair[0],NumberStyles.None,CultureInfo.InvariantCulture,out var level) || level<1 ||
                        !int.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out var pos) ||
                        !positions.TryAdd(pos,level)) throw new InvalidDataException("Invalid arrangement entry.");
                }
                if (!positions.Keys.SequenceEqual(BattlePositionPolicy.Cells.Order()))
                    throw new InvalidDataException("Incomplete battle position schedule.");
                var hash=Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { positions })));
                Execute(db,tx,"INSERT OR IGNORE INTO catalog_revisions VALUES($id,'1.4.4199','current_config-1-arrangement')",("$id",hash));
                foreach (var (pos,level) in positions)
                    Execute(db,tx,"INSERT OR IGNORE INTO battle_position_rules VALUES($id,$pos,$level)",
                        ("$id",hash),("$pos",pos),("$level",level));
                Execute(db,tx,"""
                    INSERT INTO active_config VALUES('battle_positions',$id)
                    ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id
                    """,("$id",hash));
            }
            else RejectMissingActive("battle_positions","arrangement");
            if (fields.TryGetProperty("discharge_level_limit", out var discharge))
            {
                if (!int.TryParse(discharge.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var level)
                    || level < 1) throw new InvalidDataException("Invalid discharge level.");
                var id = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { discharge = level })));
                Execute(db, tx, """
                    INSERT OR IGNORE INTO catalog_revisions VALUES($id,'1.4.4199','current_config-1-discharge_level_limit');
                    INSERT OR IGNORE INTO formation_discharge VALUES($id,$level);
                    INSERT INTO active_config VALUES('formation_discharge',$id)
                    ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
                    """, ("$id", id), ("$level", level));
            }
            else RejectMissingActive("formation_discharge","discharge_level_limit");

            // A partial current_config is valid for a fresh client. It cannot
            // silently disable a previously verified rule during a restart.
            void RejectMissingActive(string feature,string field)
            {
                using var check=Command(db,tx,"SELECT 1 FROM active_config WHERE feature=$feature",("$feature",feature));
                if (check.ExecuteScalar()!=null)
                    throw new InvalidDataException($"Incomplete current_config. Restore {field} to keep {feature}.");
            }

            var encodedSlots = fields.GetProperty("battle_number_limit").GetString() ?? "";
            var slots = new SortedDictionary<int,int>();
            foreach (string encoded in encodedSlots.Split(','))
            {
                var pair = encoded.Split('|');
                if (pair.Length != 2 ||
                    !int.TryParse(pair[0],NumberStyles.None,CultureInfo.InvariantCulture,out int minLevel) || minLevel < 1 ||
                    !int.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out int slot) || slot < 1 ||
                    !slots.TryAdd(slot,minLevel))
                    throw new InvalidDataException("Invalid main formation slot configuration.");
            }

            if (!slots.Keys.SequenceEqual(Enumerable.Range(1, 6)))
                throw new InvalidDataException("The baseline requires exactly six main formation positions.");
            string revision = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(slots)));
            Execute(db,tx,"INSERT OR IGNORE INTO catalog_revisions VALUES($id,'1.4.4199','current_config-1-battle_number_limit')",
                ("$id",revision));
            foreach (var (slot,minLevel) in slots)
                Execute(db,tx,"INSERT OR IGNORE INTO main_formation_slot_rules VALUES($id,$slot,$level)",
                    ("$id",revision), ("$slot",slot), ("$level",minLevel));
            Execute(db,tx,"""
                INSERT INTO active_config VALUES('main_formation',$id)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id
                """, ("$id",revision));
        }
        tx.Commit();
    }

    public (string Revision, int MinimumLevel)? Discharge()
    {
        using var db = catalog.Open();
        using var query = Command(db, null, """
            SELECT d.revision_id,d.min_level FROM formation_discharge d
            JOIN active_config a ON d.revision_id=a.revision_id WHERE a.feature='formation_discharge'
            """);
        using var result = query.ExecuteReader();
        return result.Read() ? (result.GetString(0), result.GetInt32(1)) : null;
    }

    public BattlePositionPolicy? BattlePositions()
    {
        using var db=catalog.Open();
        return BattlePositions(db,null);
    }

    public (BattlePositionPolicy? Gates,FormationSchedule? Main) Deployment()
    {
        using var db=catalog.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var result=(BattlePositions(db,tx),Read(db,tx));
        tx.Commit();
        return result;
    }

    private static BattlePositionPolicy? BattlePositions(SqliteConnection db,SqliteTransaction? tx)
    {
        using var query=Command(db,tx,"""
            SELECT r.revision_id,r.position,r.min_level FROM active_config a
            JOIN battle_position_rules r ON r.revision_id=a.revision_id
            WHERE a.feature='battle_positions' ORDER BY r.position
            """);
        using var rows=query.ExecuteReader();
        string? revision=null;
        var positions=new SortedDictionary<int,int>();
        while (rows.Read())
        {
            revision??=rows.GetString(0);
            positions.Add(rows.GetInt32(1),rows.GetInt32(2));
        }
        if (revision==null) return null;
        if (positions.Count!=6 || revision!=Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { positions }))))
            throw new InvalidDataException("Inconsistent battle position catalog.");
        return new(revision,positions);
    }

    public FormationSchedule? Read()
    {
        using var db = catalog.Open();
        return Read(db,null);
    }

    private static FormationSchedule? Read(SqliteConnection db,SqliteTransaction? tx)
    {
        using var query = Command(db,tx,"""
            SELECT r.revision_id,r.slot,r.min_level FROM active_config a
            JOIN main_formation_slot_rules r ON r.revision_id=a.revision_id
            WHERE a.feature='main_formation' ORDER BY r.slot
            """);
        using var row = query.ExecuteReader();
        string? revision = null;
        var slots = new List<FormationSlotRule>();
        while (row.Read())
        {
            revision ??= row.GetString(0);
            slots.Add(new(row.GetInt32(1),row.GetInt32(2)));
        }
        if (revision==null) return null;
        var levels=new SortedDictionary<int,int>(slots.ToDictionary(s=>s.Slot,s=>s.MinLevel));
        if (!levels.Keys.SequenceEqual(Enumerable.Range(1,6)) ||
            revision!=Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(levels))))
            throw new InvalidDataException("Inconsistent main formation catalog.");
        return new FormationSchedule(revision,slots);
    }
}
