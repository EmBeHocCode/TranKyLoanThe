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
public sealed record DrawMaterial(int TemplateId,int Quantity);
public sealed record DrawCost(DrawMaterial? Item,DrawMaterial? Token,DrawMaterial? FirstToken=null);
public sealed record RecruitmentCosts(int PoolId,DrawCost Single,DrawCost Multi,bool? FirstDiscount);
public sealed record RecruitmentRules(int? VipLevel,int VipId,int? CooldownReduction,RecruitmentPool[] Pools)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RecruitmentCosts[]? Costs { get; init; }
}
public sealed record RecruitmentPolicy(string Revision,RecruitmentRules Rules)
{
    // Price edits do not change counters, recovery clocks or display intervals.
    public string CounterRevision => Rules.Costs==null ? Revision :
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(Rules with {Costs=null})));
}

public sealed partial class AssetCatalog
{
    private static void ImportRecruitment(SqliteConnection db,SqliteTransaction tx,string directory,JsonElement source,
        SqliteConnection normal,SqliteConnection item,HashSet<int> extraItems)
    {
        RecruitmentRules? rules;
        try
        {
            rules=source.Deserialize<RecruitmentRules>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                AllowDuplicateProperties=false, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
                NumberHandling=JsonNumberHandling.Strict, PropertyNameCaseInsensitive=false
            });
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Invalid recruitment field or numeric type.",ex);
        }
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
        if (rules.Costs is { } costs)
        {
            var seen=new HashSet<int>();
            bool Valid(DrawMaterial? value)=>value==null || (value.Quantity>0 && value.TemplateId>0 &&
                (extraItems.Contains(value.TemplateId) || ContainsItem(normal,item,value.TemplateId)));
            bool ValidCost(DrawCost? c)=>c?.Item!=null &&
                Valid(c.Item) && Valid(c.Token) && Valid(c.FirstToken);
            if (costs.Length==0 || costs.Any(c=>c==null || c.PoolId is not (1 or 2) || !seen.Add(c.PoolId) ||
                c.FirstDiscount==null || !ValidCost(c.Single) || !ValidCost(c.Multi) ||
                c.Single.FirstToken!=null || c.FirstDiscount!=(c.Multi.FirstToken!=null) ||
                (c.FirstDiscount==true && (c.PoolId!=2 || c.Multi.Token==null))))
                throw new InvalidDataException("Invalid recruitment material display rules.");
        }
        // The first interval wins ties in the reader. Preserve its supplied order.
        var bytes=JsonSerializer.SerializeToUtf8Bytes(rules with {
            Pools=rules.Pools.OrderBy(p=>p.Id).ToArray(),Costs=rules.Costs?.OrderBy(p=>p.PoolId).ToArray()});
        var revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        var json=System.Text.Encoding.UTF8.GetString(bytes);
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','recruitment-vip0');
            INSERT OR IGNORE INTO recruitment_rules VALUES($r,$json);
            """,("$r",revision),("$json",json));
        using var stored=Command(db,tx,"""
            SELECT rules_json FROM recruitment_rules r JOIN catalog_revisions c ON c.id=r.revision_id
            WHERE c.id=$r AND c.client_build='1.4.4199' AND c.source_kind='recruitment-vip0'
            """,("$r",revision));
        if (stored.ExecuteScalar() as string!=json)
            throw new InvalidDataException("Recruitment revision does not match stored rules.");
        Execute(db,tx,"""
            INSERT INTO active_config VALUES('recruitment',$r)
              ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision));
    }

    public RecruitmentPolicy? Recruitment()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT c.id,r.rules_json FROM active_config a
            JOIN catalog_revisions c ON c.id=a.revision_id
            JOIN recruitment_rules r ON r.revision_id=c.id
            WHERE a.feature='recruitment' AND c.client_build='1.4.4199' AND c.source_kind='recruitment-vip0'
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var revision=row.GetString(0);
        var bytes=System.Text.Encoding.UTF8.GetBytes(row.GetString(1));
        if (Convert.ToHexStringLower(SHA256.HashData(bytes))!=revision) return null;
        return new(revision,JsonSerializer.Deserialize<RecruitmentRules>(bytes)!);
    }
}
