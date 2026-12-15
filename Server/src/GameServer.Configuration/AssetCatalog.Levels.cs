using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Persistence;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

// Arrays use exp_0 as their first element. Indexing must match LevelUpExpReader.
public sealed record LevelRules(int[] Factor, Dictionary<int,int> ItemExp, Dictionary<int,int> HeroCurves,
    Dictionary<int,int[]> Curves);

public sealed partial class AssetCatalog
{
    private static void ImportLevels(Microsoft.Data.Sqlite.SqliteConnection db, Microsoft.Data.Sqlite.SqliteTransaction tx,
        JsonElement source, HashSet<int> heroes)
    {
        var rules = source.Deserialize<LevelRules>(JsonSerializerOptions.Web);
        if (rules is not { Factor.Length:3,ItemExp.Count:4,HeroCurves.Count:>0,Curves.Count:>0 }
            || rules.Factor[0]<0 || rules.Factor[2]<1
            || rules.ItemExp.Any(x=>x.Value<=0 || ItemBagCatalog.TableFor(x.Key)==null)
            || rules.HeroCurves.Any(x=>!heroes.Contains(x.Key) || !rules.Curves.ContainsKey(x.Value))
            || rules.Curves.Any(x=>x.Key<=0 || x.Value is not {Length:>=2} || x.Value.Any(v=>v<0)))
            throw new InvalidDataException("Invalid hero EXP projection.");
        using var current = Command(db,tx,"""
            SELECT rules_json FROM hero_level_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='hero_exp')
            """);
        if (current.ExecuteScalar() is string json)
        {
            var prior = JsonSerializer.Deserialize<LevelRules>(json)!;
            foreach (var (id,curve) in prior.HeroCurves)
                if (!rules.HeroCurves.TryGetValue(id,out var replacement) ||
                    rules.Curves[replacement].Length < prior.Curves[curve].Length)
                    throw new InvalidDataException("Incomplete replacement EXP curves.");
        }
        // Lua pairs() has no ordering guarantee. An equivalent export must keep its revision.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(rules with {
            ItemExp=rules.ItemExp.OrderBy(x=>x.Key).ToDictionary(),
            HeroCurves=rules.HeroCurves.OrderBy(x=>x.Key).ToDictionary(),
            Curves=rules.Curves.OrderBy(x=>x.Key).ToDictionary()
        });
        var revision = Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','hero-exp');
            INSERT OR IGNORE INTO hero_level_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('hero_exp',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """, ("$r",revision), ("$json",System.Text.Encoding.UTF8.GetString(bytes)));
    }

    public LevelRules? LevelRules()
    {
        using var db = catalog.Open();
        using var query = Command(db,null,"""
            SELECT rules_json FROM hero_level_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='hero_exp')
            """);
        return query.ExecuteScalar() is string json ? JsonSerializer.Deserialize<LevelRules>(json) : null;
    }
}
