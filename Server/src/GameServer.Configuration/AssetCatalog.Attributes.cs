using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;
using Values = System.Collections.Generic.SortedDictionary<int,double>;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed record GiftEffect(int Id, double[][]? Additions);
public sealed record HeroFactors(int PrototypeId, int[] Display, Values Base, Values? Grow, Values? Progress,
    Values? UpgradeBase, SortedDictionary<int,GiftEffect>? Gifts);
public sealed record ArmFactors(Values Base, Values? Grow)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<int,GiftEffect>? StrengthGifts { get; init; }

    // ArmItem._calculateAttrBase iterates base_ids only. Zero is a real input,
    // while NULL in a local grant means the initial level has not been verified.
    public IReadOnlyDictionary<int,double>? AtLevel(int? level) => level is >=0 ?
        Base.ToDictionary(p=>p.Key,p=>p.Value+(level.Value-1)*(Grow?.GetValueOrDefault(p.Key) ?? 0)) : null;
}
public sealed record AttributeRules(int[] Tri, Values Weights, SortedDictionary<int,HeroFactors> Heroes,
    SortedDictionary<int,ArmFactors>? Arms);
public sealed record AttributePolicy(string Revision, AttributeRules Rules);

public sealed partial class AssetCatalog
{
    private static void ImportAttributes(SqliteConnection db, SqliteTransaction tx, string directory,
        JsonElement source, HashSet<int> heroes, HashSet<int> arms)
    {
        using var names=Reference(directory,"affix.db");
        using var ui=Reference(directory,"hero_interface.db");
        using var gifts=Reference(directory,"herogift.db");
        var affixes=Ids(names,"SELECT id FROM affix WHERE id>0");
        var knownGifts=Ids(gifts,"SELECT id FROM herogift WHERE id>0");
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web) { AllowDuplicateProperties=false };
        var rules=source.Deserialize<AttributeRules>(options);
        bool ValidKeys(int[]? ids,int count) => ids?.Length==count && ids.Distinct().Count()==count && ids.All(affixes.Contains);
        static bool Number(double value) => double.IsFinite(value) && Math.Abs(value)<=int.MaxValue;
        bool Valid(Values? map) => map==null || map.All(p=>affixes.Contains(p.Key) && Number(p.Value));
        bool Gift(GiftEffect? effect) => effect!=null && knownGifts.Contains(effect.Id) &&
            (effect.Additions==null || effect.Additions.All(a=>a is {Length:2} && a[0]==(int)a[0] &&
                affixes.Contains((int)a[0]) && Number(a[1])));
        if (!Ids(ui,"SELECT id FROM hero_interface WHERE id=1").Contains(1) ||
            rules?.Heroes is not {Count:>0} || !ValidKeys(rules.Tri,3) ||
            rules.Weights is not {Count:>0} || !Valid(rules.Weights))
            throw new InvalidDataException("Incomplete attribute policy.");
        foreach (var (id,h) in rules.Heroes)
            if (!heroes.Contains(id) || h==null || h.PrototypeId<=0 || !ValidKeys(h.Display,4) ||
                h.Base is not {Count:>0} || !Valid(h.Base) || !Valid(h.Grow) || !Valid(h.Progress) ||
                !Valid(h.UpgradeBase) || h.Gifts?.Any(p=>p.Key<0 || !Gift(p.Value))==true)
                throw new InvalidDataException("Invalid hero attribute projection.");
        foreach (var (id,a) in rules.Arms ?? [])
            if (!arms.Contains(id) || a?.Base is not {Count:>0} || !Valid(a.Base) || !Valid(a.Grow) ||
                a.StrengthGifts?.Any(p=>p.Key<0 || !Gift(p.Value) || p.Value.Additions is not { Length:>0 })==true)
                throw new InvalidDataException("Invalid arm attribute projection.");

        using var old=Command(db,tx,"""
            SELECT rules_json FROM attribute_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='attributes')
            """);
        if (old.ExecuteScalar() is string prior)
        {
            var before=JsonSerializer.Deserialize<AttributeRules>(prior)!;
            if (before.Heroes.Keys.Except(rules.Heroes.Keys).Any() ||
                before.Arms?.Any(pair=>rules.Arms?.GetValueOrDefault(pair.Key) is not { } replacement ||
                    pair.Value.StrengthGifts?.Keys.Any(step=>replacement.StrengthGifts?.ContainsKey(step)!=true)==true)==true)
                throw new InvalidDataException("Incomplete attribute replacement.");
        }
        var json=JsonSerializer.SerializeToUtf8Bytes(rules);
        var revision=Convert.ToHexStringLower(SHA256.HashData(json));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','hero-attributes');
            INSERT OR IGNORE INTO attribute_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('attributes',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(json)));
    }

    private volatile AttributePolicy? cachedAttributes;
    public AttributePolicy? Attributes()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM attribute_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='attributes')
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var revision=row.GetString(0);
        var cached=cachedAttributes;
        if (cached?.Revision==revision) return cached;
        var policy=new AttributePolicy(revision,JsonSerializer.Deserialize<AttributeRules>(row.GetString(1))!);
        cachedAttributes=policy;
        return policy;
    }
}
