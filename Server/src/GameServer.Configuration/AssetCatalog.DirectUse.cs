using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    // Only reviewed rewards. Never infer drops from item_direct membership.
    private static void ImportDirectUse(SqliteConnection db,SqliteTransaction tx,SqliteConnection normal,
        SqliteConnection item,JsonElement source,HashSet<int> heroes,HashSet<int> arms,
        IReadOnlyDictionary<int,FragmentRule> fragments)
    {
        var rules=source.Deserialize<DirectUseRule[]>(new JsonSerializerOptions(JsonSerializerOptions.Web)
            { AllowDuplicateProperties=false, UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow });
        if (rules is not {Length:>0}) throw new InvalidDataException("Empty direct-use catalog.");
        var ids=new HashSet<int>();
        using var active=Command(db,tx,"""
            SELECT rules_json FROM direct_use_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='direct_use')
            """);
        var previous=active.ExecuteScalar() is string prior
            ? JsonSerializer.Deserialize<DirectUseRule[]>(prior)!.ToDictionary(r=>r.TemplateId) : [];
        foreach (var rule in rules)
        {
            if (rule is not {MinimumLevel:>0,Rewards.Length:>0} ||
                rule is not ({Mode:"fixedUnrestricted",LimitUse:not null,BagInputLimit:null,SelectMaxNum:null} or
                    {Mode:"choice",LimitUse:null,BagInputLimit:>0,SelectMaxNum:null or >0}) ||
                rule.MaximumLevelExclusive<=rule.MinimumLevel || !ids.Add(rule.TemplateId) ||
                rule.DelayDays<=0 || rule.DailyLimit<=0 || (rule.DailyLimit!=null && rule.LimitUse!=true) ||
                (rule.UseBagIds is { } bags && (bags.Length==0 || bags.Any(b=>b is not (1 or 2)) ||
                    bags.Distinct().Count()!=bags.Length)) ||
                ItemBagCatalog.TableFor(rule.TemplateId)!="item_direct" || !ContainsItem(normal,item,rule.TemplateId))
                throw new InvalidDataException("Unverified direct item or gates.");
            if (previous.TryGetValue(rule.TemplateId,out var old) &&
                ((old.DailyLimit!=null && rule.DailyLimit==null) || (old.DelayDays!=null && rule.DelayDays==null)))
                throw new InvalidDataException("Missing reviewed direct item timing.");
            var seen=new HashSet<(int,int)>();
            foreach (var p in rule.Rewards)
            {
                if (p is not {Amount:>0,ExpireTime:null} || !seen.Add((p.Type,p.TemplateId)) || !ValidPrize(p,rule.Mode=="choice"))
                    throw new InvalidDataException("Unsupported or duplicate direct payout.");
            }
        }
        bool ValidPrize(GrowthPrize p,bool choice)
        {
            if (p.Type==5)
                return choice && p.PrototypeId>0 && p.InitialLevel==null && heroes.Contains(p.TemplateId);
            if (p.PrototypeId!=null) return false;
            if (p.Type==4 && p.TemplateId is >100000 and <=180000)
                return choice && arms.Contains(p.TemplateId) && p.InitialLevel is null or >=0;
            if (p.InitialLevel!=null) return false;
            if (p.Type is 1 or 2 or 14) return p.TemplateId==0;
            return p.Type==4 && ((choice && fragments.ContainsKey(p.TemplateId)) ||
                ItemBagCatalog.TableFor(p.TemplateId)=="item_normal" && ContainsItem(normal,item,p.TemplateId));
        }
        // Preserve array order: the baseline submits the selected index minus one.
        Array.Sort(rules,(a,b)=>a.TemplateId.CompareTo(b.TemplateId));
        var json=JsonSerializer.SerializeToUtf8Bytes(rules);
        var revision=Convert.ToHexStringLower(SHA256.HashData(json));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','reviewed-direct-use');
            INSERT OR IGNORE INTO direct_use_rules VALUES($r,$rules);
            INSERT INTO active_config VALUES('direct_use',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$rules",System.Text.Encoding.UTF8.GetString(json)));
    }

    public (string Revision,Dictionary<int,DirectUseRule> Rules)? DirectUse()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM direct_use_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='direct_use')
            """);
        using var row=query.ExecuteReader();
        return row.Read() ? (row.GetString(0),JsonSerializer.Deserialize<DirectUseRule[]>(row.GetString(1))!
            .ToDictionary(r=>r.TemplateId)) : null;
    }
}
