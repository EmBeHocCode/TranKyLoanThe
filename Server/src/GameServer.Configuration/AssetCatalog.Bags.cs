using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    private static void ImportBags(SqliteConnection db, SqliteTransaction tx, string directory, JsonElement source)
    {
        using var bags = Reference(directory,"bag.db");
        using var vip = Reference(directory,"vip.db");
        var ids = Ids(bags,"SELECT id FROM bag WHERE id IN (1,2)");
        var levels = Ids(vip,"SELECT id FROM vip WHERE id>0 AND vip_level='0'");
        var rules = source.GetProperty("rules").Deserialize<BagRule[]>(JsonSerializerOptions.Web);
        if (source.GetProperty("vipLevel").GetInt32()!=0 || levels.Count!=1 ||
            !levels.Contains(source.GetProperty("vipId").GetInt32()) ||
            rules is not {Length:2} || rules.Any(r=>r==null || !ids.Contains(r.Id)) || rules[0].Id==rules[1].Id)
            throw new InvalidDataException("Expected the two baseline bags and the Dev VIP 0 row.");
        foreach (var rule in rules)
        {
            if (rule.Base<1 || rule.VipBonus<0 || rule.Step<1 || rule.Limit<0 ||
                (long)rule.Base + (long)rule.Step*rule.Limit + rule.VipBonus > int.MaxValue ||
                rule.Prices==null)
                throw new InvalidDataException("Invalid storage bounds.");
            int previous=0;
            foreach (var tier in rule.Prices)
            {
                if (tier==null || tier.Gold<0 || tier.Until<=previous)
                    throw new InvalidDataException("Invalid storage price tier.");
                previous=tier.Until;
            }
            if (previous<rule.Limit)
                throw new InvalidDataException("Price schedule does not cover the purchase limit.");
        }
        var json = JsonSerializer.SerializeToUtf8Bytes(rules.OrderBy(r=>r.Id));
        var revision = Convert.ToHexStringLower(SHA256.HashData(json));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','bag-vip0');
            INSERT OR IGNORE INTO bag_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('bags',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """, ("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(json)));
    }

    public BagPolicy? Bags()
    {
        using var db = catalog.Open();
        using var query = Command(db,null,"""
            SELECT revision_id,rules_json FROM bag_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='bags')
            """);
        using var row = query.ExecuteReader();
        return row.Read() ? new(row.GetString(0), JsonSerializer.Deserialize<BagRule[]>(row.GetString(1))!) : null;
    }
}
