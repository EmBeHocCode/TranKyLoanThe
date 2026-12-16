using System.Globalization;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using TranKyLoanThe.GameServer.Persistence;
using System.Security.Cryptography;
using System.Text.Json;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed class LevelUnlockSchedule(string revision, IReadOnlyList<(int Node,int Level)> gates)
{
    public int? RequiredLevel(int node) => gates.FirstOrDefault(gate=>gate.Node==node).Level is >0 and var level
        ? level : null;

    public LevelUnlocks ForLevel(int level) =>
        new(revision,level,gates.Where(gate => gate.Level <= level).Select(gate => gate.Node).ToArray());
}

public sealed class ConfigCatalog(string path, string? configuredRevision = null)
{
    private const string Baseline = "1.4.4199";
    private readonly SqliteDatabase database = new(path);

    public void Initialize(string? runtimeExport)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: false);
        Execute(db, tx, CatalogSql.Read("catalog.sql"));
        Execute(db, tx, CatalogSql.Read("dev06-starters.sql"));
        if (runtimeExport != null) ImportUnlocks(db, tx, runtimeExport);
        if (!string.IsNullOrWhiteSpace(configuredRevision))
        {
            using var check = Command(db, tx, "SELECT 1 FROM feature_unlocks WHERE revision_id=$revision LIMIT 1",
                ("$revision", configuredRevision));
            if (check.ExecuteScalar() is null)
                throw new InvalidOperationException("Configured unlock revision is not available in the catalog.");
        }
        tx.Commit();
    }

    public void VerifyActiveRevisions(string manifest,string? seed=null)
    {
        using var file=JsonDocument.Parse(File.ReadAllBytes(manifest));
        var expected=file.RootElement.GetProperty("catalog").Deserialize<Dictionary<string,string>>()
            ?? throw new InvalidDataException("Missing release catalog revisions.");
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource=path, Mode=SqliteOpenMode.ReadOnly, Pooling=false
        }.ToString());
        db.Open();
        using (var readOnly=Command(db,null,"PRAGMA query_only=ON")) readOnly.ExecuteNonQuery();
        if (seed!=null)
        {
            if (!File.Exists(seed)) throw new InvalidDataException("Missing immutable catalog seed.");
            using var attach=Command(db,null,"ATTACH DATABASE $seed AS packaged",
                ("$seed",Path.GetFullPath(seed)));
            attach.ExecuteNonQuery();
        }
        using var tx=db.BeginTransaction(deferred:true);
        using var query=Command(db,tx,"SELECT feature,revision_id FROM active_config");
        using var rows=query.ExecuteReader();
        while (rows.Read())
            if (!expected.Remove(rows.GetString(0),out var revision) || revision!=rows.GetString(1))
                throw new InvalidDataException("Runtime catalog differs from release. Restore the matching database pair.");
        if (expected.Count>0) throw new InvalidDataException("Incomplete runtime catalog.");
        rows.Close();
        if (seed!=null) VerifySeed(db,tx);
        tx.Commit();
    }

    // SQLite's online backup can change page counters without changing content.
    // Compare the static schema and data, ignoring page layout and row order.
    private static void VerifySeed(SqliteConnection db,SqliteTransaction tx)
    {
        using var check=Command(db,tx,"PRAGMA main.integrity_check");
        using var keys=Command(db,tx,"PRAGMA main.foreign_key_check");
        if (check.ExecuteScalar() is not "ok" || keys.ExecuteScalar()!=null)
            throw new InvalidDataException("Invalid standalone config database.");
        Compare("sqlite_master","type,name,tbl_name,sql");
        var tables=new List<string>();
        using (var names=Command(db,tx,"SELECT name FROM packaged.sqlite_master WHERE type='table' AND name NOT GLOB 'sqlite_*'"))
        using (var reader=names.ExecuteReader())
            while (reader.Read()) tables.Add(reader.GetString(0));
        foreach (var table in tables)
        {
            if (table.Any(ch=>!char.IsAsciiLetterOrDigit(ch) && ch!='_'))
                throw new InvalidDataException("Unsupported catalog table name.");
            Compare(table,"*");
        }

        void Compare(string table,string fields)
        {
            using var diff=Command(db,tx,$"""
                SELECT (SELECT count(*) FROM main."{table}") != (SELECT count(*) FROM packaged."{table}")
                    OR EXISTS(SELECT {fields} FROM main."{table}" EXCEPT SELECT {fields} FROM packaged."{table}")
                    OR EXISTS(SELECT {fields} FROM packaged."{table}" EXCEPT SELECT {fields} FROM main."{table}")
                """);
            if (diff.ExecuteScalar() is not 0L)
                throw new InvalidDataException($"Catalog differs from packaged seed in {table}. Restore the matching backup pair.");
        }
    }

    public bool HasStarterTemplate(int templateId)
    {
        using var db = database.Open();
        using var command = Command(db, null, """
            SELECT 1 FROM starter_templates WHERE revision_id='offline-dev-06-starters' AND template_id=$id
            """, ("$id", templateId));
        return command.ExecuteScalar() is not null;
    }

    public UnlockRule? FindUnlock(int nodeId)
    {
        using var db = database.Open();
        var snapshot=VerifiedUnlocks(db,null,configuredRevision);
        if (snapshot is not { } source || !source.Rules.TryGetValue(nodeId,out var rule)) return null;
        return new UnlockRule(nodeId,rule.Level,rule.Stage,rule.Vip,source.Revision);
    }

    // Project only gates decided by level alone. Stage/VIP state must not be inferred.
    public LevelUnlockSchedule? LevelSchedule()
    {
        using var db = database.Open();
        if (VerifiedUnlocks(db,null,configuredRevision) is not { } source) return null;
        return new LevelUnlockSchedule(source.Revision,source.Rules.Where(r =>
            r.Value is { Level: > 0, Stage: null, Vip: null })
            .Select(r => (r.Key,r.Value.Level!.Value)).ToArray());
    }

    // The HUD and transaction gates must trust the same complete set of nodes.
    // Reading only the target row would accept edited thresholds under an old hash.
    private static (string Revision, SortedDictionary<int,(int? Level,int? Stage,int? Vip)> Rules)?
        VerifiedUnlocks(SqliteConnection db,
        SqliteTransaction? tx,string? configuredRevision)
    {
        using var cmd = Command(db, tx, """
            SELECT revision_id,node_id,required_level,required_stage,required_vip
            FROM feature_unlocks WHERE revision_id=COALESCE($revision,
                (SELECT revision_id FROM active_config WHERE feature='function_node')) ORDER BY node_id
            """, ("$revision", string.IsNullOrWhiteSpace(configuredRevision) ? null : configuredRevision));
        using var row = cmd.ExecuteReader();
        var rules = new SortedDictionary<int, (int? Level, int? Stage, int? Vip)>();
        string? revision = null;
        int? Read(int i) => row.IsDBNull(i) ? null : row.GetInt32(i);
        while (row.Read())
        {
            revision ??= row.GetString(0);
            rules.Add(row.GetInt32(1), (Read(2),Read(3),Read(4)));
        }
        if (revision is null || revision != UnlockRevision(rules)) return null;
        return (revision,rules);
    }

    private static string UnlockRevision(SortedDictionary<int, (int? Level, int? Stage, int? Vip)> rules)
    {
        var normalized = rules.Select(pair => new { Id = pair.Key, pair.Value.Level, pair.Value.Stage, pair.Value.Vip });
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { Build = Baseline, Nodes = normalized })));
    }

    private static void ImportUnlocks(Microsoft.Data.Sqlite.SqliteConnection db,
        Microsoft.Data.Sqlite.SqliteTransaction tx, string file)
    {
        var bytes = File.ReadAllBytes(file);
        using var json = JsonDocument.Parse(bytes);
        var root = json.RootElement;
        if (root.GetProperty("version").GetString() != Baseline)
            throw new InvalidDataException("Runtime config client build differs from the baseline.");
        var rules = new SortedDictionary<int, (int? Level, int? Stage, int? Vip)>();
        foreach (var node in root.GetProperty("function_node").EnumerateArray())
        {
            int id = node.GetProperty("id").GetInt32();
            // OpenSwitchReader also listens for task changes. An export that
            // supplies a mission cannot be safely projected as a level-only gate.
            if (ReadNumber(node,"require_mission_id") is not null)
                throw new InvalidDataException("Mission unlocks require a verified mission policy.");
            var rule = (ReadNumber(node, "require_lv"), ReadNumber(node, "require_strongh_id"), ReadNumber(node, "vip"));
            if (id < 1 || !rules.TryAdd(id, rule))
                throw new InvalidDataException("Invalid or duplicate function node.");
        }
        if (rules.Count == 0) throw new InvalidDataException("The runtime export includes no function nodes.");
        var revision = UnlockRevision(rules);

        using var existing = Command(db, tx, "SELECT 1 FROM catalog_revisions WHERE id=$id", ("$id", revision));
        if (existing.ExecuteScalar() is null)
        {
            Execute(db, tx, "INSERT INTO catalog_revisions VALUES($revision,$build,'client-runtime-export')",
                ("$revision", revision), ("$build", Baseline));
            foreach (var (id, rule) in rules)
                Execute(db, tx, "INSERT INTO feature_unlocks VALUES($revision,$id,$level,$stage,$vip)",
                    ("$revision", revision), ("$id", id), ("$level", (object?)rule.Level ?? DBNull.Value),
                    ("$stage", (object?)rule.Stage ?? DBNull.Value), ("$vip", (object?)rule.Vip ?? DBNull.Value));
        }
        else if (VerifiedUnlocks(db,tx,revision) is null)
            throw new InvalidDataException("Stored function nodes differ from the selected revision.");

        Execute(db, tx, """
            INSERT INTO active_config VALUES('function_node',$id)
            ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """, ("$id", revision));
    }

    private static int? ReadNumber(JsonElement record, string key)
    {
        if (!record.TryGetProperty(key, out var field) || field.ValueKind == JsonValueKind.Null) return null;
        var value = field.ValueKind == JsonValueKind.String ? field.GetString()?.Trim() : field.GetRawText();
        if (string.IsNullOrEmpty(value)) return null;
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number)) return number;
        throw new InvalidDataException($"Unexpected numeric value for function-node field {key}.");
    }
}
