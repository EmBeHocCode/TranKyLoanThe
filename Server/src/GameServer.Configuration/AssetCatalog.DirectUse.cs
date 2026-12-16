using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    // A reviewed, fixed payout only. BagItemProxy receives actual drops from
    // the server. item_direct membership alone never authorizes consumption.
    private static void ImportDirectUse(SqliteConnection db,SqliteTransaction tx,SqliteConnection normal,
        SqliteConnection item,JsonElement source)
    {
        var rules=source.Deserialize<DirectUseRule[]>(new JsonSerializerOptions(JsonSerializerOptions.Web)
            { UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow });
        if (rules is not {Length:>0}) throw new InvalidDataException("Empty direct-use catalog.");
        var ids=new HashSet<int>();
        foreach (var rule in rules)
        {
            if (rule is not {Mode:"fixedUnrestricted",LimitUse:not null,MinimumLevel:>0,Rewards.Length:>0} ||
                rule.MaximumLevelExclusive<=rule.MinimumLevel || !ids.Add(rule.TemplateId) ||
                ItemBagCatalog.TableFor(rule.TemplateId)!="item_direct" || !ContainsItem(normal,item,rule.TemplateId))
                throw new InvalidDataException("Unverified direct item or gates.");
            var seen=new HashSet<(int,int)>();
            foreach (var p in rule.Rewards)
            {
                if (p is not {Amount:>0,InitialLevel:null,PrototypeId:null} || !seen.Add((p.Type,p.TemplateId)) ||
                    !(p.Type is 1 or 2 or 14 && p.TemplateId==0 ||
                      p.Type==4 && ItemBagCatalog.TableFor(p.TemplateId)=="item_normal" && ContainsItem(normal,item,p.TemplateId)))
                    throw new InvalidDataException("Unsupported or duplicate direct payout.");
            }
        }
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
