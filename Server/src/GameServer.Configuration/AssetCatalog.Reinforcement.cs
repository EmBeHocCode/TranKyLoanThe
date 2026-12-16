using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

// The native reader supplies prices, never the result of a server roll.
public sealed record ReinforcementOutcome(int TemplateId, int? Level, string Mode, int TargetLevel);
public sealed record ReinforcementRules(int[] Factor, SortedDictionary<int,int> TemplateCurves,
    SortedDictionary<int,SortedDictionary<int,int>> Curves, ReinforcementOutcome[]? Outcomes);
public sealed record ReinforcementPolicy(string Revision, ReinforcementRules Rules);

public sealed partial class AssetCatalog
{
    private static void ImportReinforcement(SqliteConnection db, SqliteTransaction tx, string directory,
        JsonElement source, HashSet<int> arms)
    {
        using var prices=Reference(directory,"equip_lv_up.db");
        using var limits=Reference(directory,"level_limit.db");
        var ids=Ids(prices,"SELECT id FROM equip_lv_up WHERE id>0");
        var rules=source.Deserialize<ReinforcementRules>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            { AllowDuplicateProperties=false, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow });
        if (rules is not { Factor.Length:3, TemplateCurves.Count:>0, Curves.Count:>0 } ||
            !Ids(limits,"SELECT id FROM level_limit WHERE id=1").Contains(1) ||
            rules.Factor[0]<0 || rules.Factor[2]<1 ||
            rules.TemplateCurves.Any(x=>!arms.Contains(x.Key) || !rules.Curves.ContainsKey(x.Value)) ||
            rules.Curves.Any(x=>!ids.Contains(x.Key) || x.Value is not {Count:>0} ||
                x.Value.Any(f=>f.Key<0 || f.Value<=0)))
            throw new InvalidDataException("Invalid reinforcement prices.");
        var states=new HashSet<(int,int?,string)>();
        foreach (var row in rules.Outcomes ?? [])
        {
            if (row==null || !rules.TemplateCurves.TryGetValue(row.TemplateId,out var curve) ||
                row.Level is not >=0 || row.TargetLevel<=row.Level || row.TargetLevel>rules.Factor[2] ||
                row.Mode is not ("single" or "multi") || !states.Add((row.TemplateId,row.Level,row.Mode)))
                throw new InvalidDataException("Invalid reinforcement outcome.");
            var last=row.Mode=="single" ? row.Level.Value : row.TargetLevel-1;
            var fees=rules.Curves[curve];
            if (last-row.Level.Value>=fees.Count ||
                !Enumerable.Range(row.Level.Value,last-row.Level.Value+1).All(fees.ContainsKey))
                throw new InvalidDataException("Missing reinforcement price.");
        }
        using var current=Command(db,tx,"""
            SELECT rules_json FROM reinforcement_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='reinforcement')
            """);
        if (current.ExecuteScalar() is string json)
        {
            var prior=JsonSerializer.Deserialize<ReinforcementRules>(json)!;
            if (prior.Outcomes?.Any(x=>!states.Contains((x.TemplateId,x.Level,x.Mode)))==true ||
                prior.TemplateCurves.Any(x=>!rules.TemplateCurves.TryGetValue(x.Key,out var curve) ||
                    prior.Curves[x.Value].Keys.Except(rules.Curves[curve].Keys).Any()))
                throw new InvalidDataException("Incomplete replacement reinforcement catalog.");
        }
        var bytes=JsonSerializer.SerializeToUtf8Bytes(rules with {
            Outcomes=rules.Outcomes?.OrderBy(x=>x.TemplateId).ThenBy(x=>x.Level)
                .ThenBy(x=>x.Mode,StringComparer.Ordinal).ToArray()
        });
        var revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','reinforcement');
            INSERT OR IGNORE INTO reinforcement_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('reinforcement',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(bytes)));
    }

    public ReinforcementPolicy? Reinforcement()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM reinforcement_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='reinforcement')
            """);
        using var row=query.ExecuteReader();
        return row.Read() ? new(row.GetString(0),JsonSerializer.Deserialize<ReinforcementRules>(row.GetString(1))!) : null;
    }
}
