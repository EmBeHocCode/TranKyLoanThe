using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

// Primary and senior counter projections only. Count intervals drive display,
// never probability, reward selection or an entitlement to a specific hero.
public sealed record RecruitmentPool(int Id,int? FreeLimit,int? Cooldown,int? Recovery,int? BaseCount,
    int MultiCount,int[] Intervals);
public sealed record RecruitmentRules(int? VipLevel,int VipId,int? CooldownReduction,RecruitmentPool[] Pools);
public sealed record RecruitmentPolicy(string Revision,RecruitmentRules Rules);

public sealed partial class AssetCatalog
{
    private static void ImportRecruitment(SqliteConnection db,SqliteTransaction tx,string directory,JsonElement source)
    {
        var rules=source.Deserialize<RecruitmentRules>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            { AllowDuplicateProperties=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow });
        using var vip=Reference(directory,"vip.db");
        using var raffle=Reference(directory,"raffle.db");
        var levels=Ids(vip,"SELECT id FROM vip WHERE id>0 AND vip_level='0'");
        var ids=Ids(raffle,"SELECT id FROM raffle WHERE id IN (1,2)");
        if (rules is not {VipLevel:0,CooldownReduction:>=0,Pools.Length:2} ||
            levels.Count!=1 || !levels.Contains(rules.VipId) || ids.Count!=2 ||
            rules.Pools.Any(p=>p is not {FreeLimit:>=0,Cooldown:>=0,Recovery:>=0,BaseCount:>=0,
                MultiCount:>1,Intervals.Length:>0} || !ids.Remove(p.Id) ||
                p.Intervals.Any(n=>n<=0) || p.Intervals.Distinct().Count()!=p.Intervals.Length))
            throw new InvalidDataException("Invalid VIP 0 recruitment counters or display intervals.");
        // The first interval wins ties in the reader. Preserve its supplied order.
        var bytes=JsonSerializer.SerializeToUtf8Bytes(rules with {Pools=rules.Pools.OrderBy(p=>p.Id).ToArray()});
        var revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','recruitment-vip0');
            INSERT OR IGNORE INTO recruitment_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('recruitment',$r)
              ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(bytes)));
    }

    public RecruitmentPolicy? Recruitment()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM recruitment_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='recruitment')
            """);
        using var row=query.ExecuteReader();
        return row.Read() ? new(row.GetString(0),JsonSerializer.Deserialize<RecruitmentRules>(row.GetString(1))!) : null;
    }
}
