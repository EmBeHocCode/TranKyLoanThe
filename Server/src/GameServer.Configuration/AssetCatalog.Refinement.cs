using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed record RefinableArm(int? IfProgress, int Quality, int CurveId, double[][] Gains,
    SortedDictionary<int,GiftEffect>? Gifts, bool? ManualItemsOnly);
public sealed record RefinementPayment(int TemplateId, int? Level, int? CurrentExp, int Steps,
    bool? ItemsOnly, SortedDictionary<int,int> Materials);
public sealed record RefinementRules(int[] Factor, int[][]? RedLimits, int? SingleLevel, int? MultiVip,
    SortedDictionary<int,int> ItemExp, SortedDictionary<int,int[]> Curves,
    SortedDictionary<int,RefinableArm> Arms, RefinementPayment[]? Payments);
public sealed record RefinementPolicy(string Revision, RefinementRules Rules);

public sealed partial class AssetCatalog
{
    private static void ImportRefinement(SqliteConnection db, SqliteTransaction tx, string directory,
        SqliteConnection normal, JsonElement source, HashSet<int> arms)
    {
        using var curves=Reference(directory,"level_up_exp.db");
        using var limits=Reference(directory,"level_limit.db");
        using var affixes=Reference(directory,"affix.db");
        using var gifts=Reference(directory,"herogift.db");
        using var vip=Reference(directory,"vip.db");
        var keys=Ids(affixes,"SELECT id FROM affix WHERE id>0");
        var giftIds=Ids(gifts,"SELECT id FROM herogift WHERE id>0");
        var curveIds=Ids(curves,"SELECT id FROM level_up_exp WHERE id>0");
        var items=Ids(normal,"SELECT id FROM item_normal WHERE id>0 AND type='10'");
        bool Valid(double[][]? rows)=>rows is { Length:>0 } && rows.All(p=>p is {Length:2} &&
            p[0]==(int)p[0] && keys.Contains((int)p[0]) && double.IsFinite(p[1]) && Math.Abs(p[1])<=int.MaxValue);
        var rules=source.Deserialize<RefinementRules>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            { AllowDuplicateProperties=false, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow });
        if (rules is not {Factor.Length:3,ItemExp.Count:4,Curves.Count:>0,Arms.Count:>0} ||
            !Ids(limits,"SELECT id FROM level_limit WHERE id=1").Contains(1) ||
            rules.Factor[0]<0 || rules.Factor[2]<1 || rules.SingleLevel is <0 ||
            rules.MultiVip is int minVip && !Ids(vip,"SELECT CAST(vip_level AS INTEGER) FROM vip WHERE id>0").Contains(minVip) ||
            rules.RedLimits?.Any(p=>p is not { Length:2 } || p[0]<0 || p[1]<0)==true ||
            !items.SetEquals(rules.ItemExp.Keys) || rules.ItemExp.Values.Any(n=>n<1) ||
            rules.Curves.Any(p=>!curveIds.Contains(p.Key) || p.Value is not {Length:>0} || p.Value.Any(n=>n<=0)) ||
            rules.Arms.Any(p=>!arms.Contains(p.Key) || p.Value is not { IfProgress:1,Quality:>0 } ||
                !rules.Curves.ContainsKey(p.Value.CurveId) || !Valid(p.Value.Gains) ||
                p.Value.Quality>=6 && rules.RedLimits is not {Length:>0} ||
                p.Value.Gifts?.Any(x=>x.Key<0 || x.Value==null || !giftIds.Contains(x.Value.Id) ||
                    !Valid(x.Value.Additions))==true))
            throw new InvalidDataException("Invalid refinement projection.");
        var states=new HashSet<(int,int?,int?,int)>();
        foreach (var p in rules.Payments ?? [])
        {
            if (p==null || !rules.Arms.TryGetValue(p.TemplateId,out var arm) || p.ItemsOnly!=true ||
                p.Level is not >=0 || p.CurrentExp is not >=0 || p.Steps is not (1 or 10) ||
                (p.Steps==1 ? rules.SingleLevel : rules.MultiVip)==null ||
                !states.Add((p.TemplateId,p.Level,p.CurrentExp,p.Steps)) ||
                p.Materials is not { Count:>0 and <=4 } ||
                p.Materials.Any(x=>x.Value<=0 || !items.Contains(x.Key)))
                throw new InvalidDataException("Invalid direct refinement payment.");
            var curve=rules.Curves[arm.CurveId];
            int start=p.Level.Value;
            if (start>curve.Length-p.Steps || p.CurrentExp>=curve[start] ||
                p.Materials.Sum(x=>(decimal)rules.ItemExp[x.Key]*x.Value)!=
                    curve.Skip(start).Take(p.Steps).Sum(x=>(long)x)-p.CurrentExp.Value)
                throw new InvalidDataException("Refinement cost does not match EXP.");
        }
        using var current=Command(db,tx,"""
            SELECT rules_json FROM refinement_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='refinement')
            """);
        if (current.ExecuteScalar() is string json)
        {
            var old=JsonSerializer.Deserialize<RefinementRules>(json)!;
            if (old.Arms.Any(x=>!rules.Arms.TryGetValue(x.Key,out var replacement) ||
                rules.Curves[replacement.CurveId].Length<old.Curves[x.Value.CurveId].Length ||
                x.Value.ManualItemsOnly==true && replacement.ManualItemsOnly!=true ||
                x.Value.Gifts?.Keys.Any(k=>replacement.Gifts?.ContainsKey(k)!=true)==true) ||
                old.Payments?.Any(p=>!states.Contains((p.TemplateId,p.Level,p.CurrentExp,p.Steps)))==true)
                throw new InvalidDataException("Incomplete refinement replacement.");
        }
        var bytes=JsonSerializer.SerializeToUtf8Bytes(rules with {
            Payments=rules.Payments?.OrderBy(x=>x.TemplateId).ThenBy(x=>x.Level)
                .ThenBy(x=>x.CurrentExp).ThenBy(x=>x.Steps).ToArray()
        });
        var revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','refinement');
            INSERT OR IGNORE INTO refinement_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('refinement',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(bytes)));
    }

    private volatile RefinementPolicy? cachedRefinement;
    public RefinementPolicy? Refinement()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM refinement_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='refinement')
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var cached=cachedRefinement;
        if (cached?.Revision==row.GetString(0)) return cached;
        var result=new RefinementPolicy(row.GetString(0),JsonSerializer.Deserialize<RefinementRules>(row.GetString(1))!);
        cachedRefinement=result;
        return result;
    }
}
