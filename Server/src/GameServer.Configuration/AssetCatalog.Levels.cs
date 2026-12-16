using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

// Arrays use exp_0 as their first element. Indexing must match LevelUpExpReader.
public sealed record LevelRules(int[] Factor, Dictionary<int,int> ItemExp, Dictionary<int,int> HeroCurves,
    Dictionary<int,int[]> Curves)
{
    // Only explicit, reviewed item-only costs. Native exp_item order is not a payment rule.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public LevelPayment[]? Payments { get; init; }

    // UserData.levelMax is independent of the companion level factor.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? PlayerLevelLimit { get; init; }

    // HeroInfo.updateLevel adds the reported delta. A material list alone
    // never authorizes carry, rounding, clipping or crossing another level.
    public long? ResolveTotal(LevelPayment payment,int[] curve,int limit,SortedDictionary<int,int> cost)
    {
        int level=payment.Level,target=payment.TargetLevel;
        if (level<1 || target<=level || target>limit || target>curve.Length ||
            payment.CurrentExp is not int earned || earned<0 || earned>=curve[level]) return null;
        var steps=curve[level..target];
        if (steps.Any(x=>x<=0)) return null;
        long needed=steps.Sum(x=>(long)x)-earned;
        long granted=payment.GrantedExp??needed;
        if (granted<needed || cost.Sum(x=>(decimal)x.Value*ItemExp[x.Key])!=granted)
            return null;
        if (granted>needed && (target>=limit || target>=curve.Length || granted-needed>=curve[target]))
            return null;
        long total=curve.Take(target).Sum(x=>(long)x)+(granted-needed);
        return total<=9007199254740991L ? total : null;
    }
}
public sealed record LevelPolicy(string Revision, LevelRules Rules);

public sealed partial class AssetCatalog
{
    private static void ImportLevels(Microsoft.Data.Sqlite.SqliteConnection db, Microsoft.Data.Sqlite.SqliteTransaction tx,
        JsonElement source, HashSet<int> heroes)
    {
        var rules = source.Deserialize<LevelRules>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            { AllowDuplicateProperties=false, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow });
        if (rules is not { Factor.Length:3,ItemExp.Count:4,HeroCurves.Count:>0,Curves.Count:>0 }
            || rules.Factor[0]<0 || rules.Factor[2]<1 || rules.PlayerLevelLimit is <1
            || rules.ItemExp.Any(x=>x.Value<=0 || ItemBagCatalog.TableFor(x.Key)==null)
            || rules.HeroCurves.Any(x=>!heroes.Contains(x.Key) || !rules.Curves.ContainsKey(x.Value))
            || rules.Curves.Any(x=>x.Key<=0 || x.Value is not {Length:>=2} || x.Value.Any(v=>v<0)))
            throw new InvalidDataException("Invalid hero EXP projection.");
        var keys=new HashSet<(int,int,int?,string)>();
        foreach (var payment in rules.Payments ?? [])
        {
            if (payment==null || !rules.HeroCurves.TryGetValue(payment.TemplateId,out var curveId) ||
                payment.Mode is not ("single" or "auto") || payment.ItemsOnly!=true ||
                payment.Level<1 || payment.CurrentExp is not >=0 ||
                !keys.Add((payment.TemplateId,payment.Level,payment.CurrentExp,payment.Mode)) ||
                payment.TargetLevel<=payment.Level || payment.TargetLevel>rules.Curves[curveId].Length ||
                payment.TargetLevel>rules.Factor[2] ||
                (payment.Mode=="single" && payment.TargetLevel!=payment.Level+1) ||
                payment.AlternativeCosts is {Length:0})
                throw new InvalidDataException("Invalid level payment.");
            var costs=new HashSet<string>(StringComparer.Ordinal);
            foreach (var cost in (payment.AlternativeCosts??[]).Prepend(payment.ItemCost))
            {
                if (cost is not {Count:>0 and <=4} ||
                    cost.Any(x=>x.Value<=0 || !rules.ItemExp.ContainsKey(x.Key)) ||
                    !costs.Add(JsonSerializer.Serialize(cost)) ||
                    rules.ResolveTotal(payment,rules.Curves[curveId],rules.Factor[2],cost)==null)
                    throw new InvalidDataException("Unverified or repeated level cost, EXP grant or target interval.");
            }
        }
        using var current = Command(db,tx,"""
            SELECT rules_json FROM hero_level_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='hero_exp')
            """);
        if (current.ExecuteScalar() is string json)
        {
            var prior = JsonSerializer.Deserialize<LevelRules>(json)!;
            if (prior.PlayerLevelLimit is int limit && (rules.PlayerLevelLimit??0)<limit)
                throw new InvalidDataException("Missing or reduced player level limit.");
            if (prior.Payments?.Any(p=>!keys.Contains((p.TemplateId,p.Level,p.CurrentExp,p.Mode)))==true)
                throw new InvalidDataException("Incomplete replacement level costs.");
            foreach (var (id,curve) in prior.HeroCurves)
            {
                var previous=prior.Curves[curve];
                if (!rules.HeroCurves.TryGetValue(id,out var replacement) ||
                    rules.Curves[replacement].Length < previous.Length)
                    throw new InvalidDataException("Incomplete replacement EXP curves.");
                // Player and companion rows store cumulative EXP. A new price or a new
                // curve ID is safe only if earned thresholds keep their old meaning.
                // Reader exports may have trailing zeroes reserved for future levels.
                int used=Math.Max(1,Array.FindLastIndex(previous,x=>x>0)+1);
                if (!previous.AsSpan(0,used).SequenceEqual(rules.Curves[replacement].AsSpan(0,used)))
                    throw new InvalidDataException("Changing established EXP thresholds requires a player migration.");
            }
        }
        // Lua pairs() has no ordering guarantee. An equivalent export must keep its revision.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(rules with {
            ItemExp=rules.ItemExp.OrderBy(x=>x.Key).ToDictionary(),
            HeroCurves=rules.HeroCurves.OrderBy(x=>x.Key).ToDictionary(),
            Curves=rules.Curves.OrderBy(x=>x.Key).ToDictionary(),
            Payments=rules.Payments?.OrderBy(x=>x.TemplateId).ThenBy(x=>x.Level)
                .ThenBy(x=>x.CurrentExp).ThenBy(x=>x.Mode,StringComparer.Ordinal).ToArray()
        });
        var revision = Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','hero-exp');
            INSERT OR IGNORE INTO hero_level_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('hero_exp',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """, ("$r",revision), ("$json",System.Text.Encoding.UTF8.GetString(bytes)));
    }

    public LevelRules? LevelRules() => Levels()?.Rules;

    public LevelPolicy? Levels()
    {
        using var db = catalog.Open();
        using var query = Command(db,null,"""
            SELECT revision_id,rules_json FROM hero_level_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='hero_exp')
            """);
        using var row=query.ExecuteReader();
        return row.Read() ? new(row.GetString(0),JsonSerializer.Deserialize<LevelRules>(row.GetString(1))!) : null;
    }
}
