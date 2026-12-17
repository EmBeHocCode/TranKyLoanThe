using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    private sealed record DirectDocument(DirectUseRule[] Rules,BoxPolicy? Boxes);

    // Existing array-only catalogs keep their original bytes and revision.
    private static DirectDocument ReadDirect(string json) => json.TrimStart().StartsWith('[')
        ? new(JsonSerializer.Deserialize<DirectUseRule[]>(json)!,null)
        : JsonSerializer.Deserialize<DirectDocument>(json)!;

    // Only reviewed rewards. Never infer drops from item_direct membership.
    private static void ImportDirectUse(SqliteConnection db,SqliteTransaction tx,SqliteConnection normal,
        SqliteConnection item,JsonElement source,HashSet<int> heroes,HashSet<int> arms,
        IReadOnlyDictionary<int,FragmentRule> fragments,HashSet<int> extraItems,Dictionary<int,int> prototypes,JsonElement? boxSource)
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
            ? ReadDirect(prior).Rules.ToDictionary(r=>r.TemplateId) : [];
        WardrobePolicy? wardrobe=null;
        for (int index=0;index<rules.Length;index++)
        {
            var rule=rules[index];
            if (rule is not {MinimumLevel:>0,Rewards.Length:>0} ||
                rule is not ({Mode:"fixedUnrestricted",LimitUse:not null,BagInputLimit:null,SelectMaxNum:null} or
                    {Mode:"choice",LimitUse:null,BagInputLimit:>0,SelectMaxNum:null or >0}) ||
                rule.MaximumLevelExclusive<=rule.MinimumLevel || !ids.Add(rule.TemplateId) ||
                rule.DelayDays<=0 || rule.DailyLimit<=0 || (rule.DailyLimit!=null && rule.LimitUse!=true) ||
                (rule.CampaignChapters is { } milestones && (rule.Mode!="fixedUnrestricted" || rule.DelayDays!=null ||
                    milestones.Length==0 || milestones.Any(n=>n<=2) || milestones.Distinct().Count()!=milestones.Length)) ||
                (rule.UseBagIds is { } bags && (bags.Length==0 || bags.Any(b=>b is not (1 or 2)) ||
                    bags.Distinct().Count()!=bags.Length)) ||
                ItemBagCatalog.TableFor(rule.TemplateId)!="item_direct" || !ContainsItem(normal,item,rule.TemplateId))
                throw new InvalidDataException("Unverified direct item or gates.");
            if (previous.TryGetValue(rule.TemplateId,out var old) &&
                ((old.DailyLimit!=null && rule.DailyLimit==null) || (old.DelayDays!=null && rule.DelayDays==null)))
                throw new InvalidDataException("Missing reviewed direct item timing.");
            if (rule.WardrobeRevision!=null) throw new InvalidDataException("Wardrobe revision is derived.");
            if (rule.Rewards.Any(p=>p?.Type==26))
            {
                wardrobe??=ReadWardrobe(db,tx) ?? throw new InvalidDataException("Missing direct wardrobe.");
                if (rule.Rewards.Any(p=>p is not {Type:26,Amount:1} ||
                        wardrobe.Outfits.GetValueOrDefault(p.TemplateId) is not {BuiltIn:false,Seconds:0}) ||
                    rule.Mode!="choice" && rule.Rewards.Length!=1 || rule.CampaignChapters!=null)
                    throw new InvalidDataException("Unsupported fashion entitlement.");
                rules[index]=rule with {WardrobeRevision=wardrobe.Revision};
            }
            var seen=new HashSet<(int,int)>();
            foreach (var p in rule.Rewards)
            {
                if (p is not {Amount:>0,ExpireTime:null} || !seen.Add((p.Type,p.TemplateId)) || !ValidPrize(p))
                    throw new InvalidDataException("Unsupported or duplicate direct payout.");
            }
        }
        // An item can yield another reviewed box. Reject unresolved links and
        // cycles across both fixed and selectable payouts before activation.
        var edges=rules.ToDictionary(r=>r.TemplateId,r=>r.Rewards
            .Where(p=>p.Type==4 && ItemBagCatalog.TableFor(p.TemplateId)=="item_direct")
            .Select(p=>p.TemplateId).ToArray());
        var incoming=ids.ToDictionary(id=>id,_=>0);
        foreach (int child in edges.Values.SelectMany(destinations=>destinations))
        {
            if (!ids.Contains(child)) throw new InvalidDataException("Missing nested box policy.");
            incoming[child]++;
        }
        var roots=new Queue<int>(ids.Where(id=>incoming[id]==0));
        var visited=0;
        while (roots.TryDequeue(out int parent))
        {
            visited++;
            foreach (int child in edges[parent]) if (--incoming[child]==0) roots.Enqueue(child);
        }
        if (visited!=ids.Count) throw new InvalidDataException("Circular direct payout.");
        if (previous.Values.Any(old=>(old.DelayDays!=null || old.DailyLimit!=null) && !ids.Contains(old.TemplateId)))
            throw new InvalidDataException("Missing reviewed direct item timing.");
        bool ValidPrize(GrowthPrize p)
        {
            if (p.Type==5)
                return p.PrototypeId>0 && p.InitialLevel==null && heroes.Contains(p.TemplateId) &&
                    (!prototypes.TryGetValue(p.TemplateId,out var expected) || p.PrototypeId==expected);
            if (p.PrototypeId!=null) return false;
            if (p.Type==4 && p.TemplateId is >100000 and <=180000)
                return arms.Contains(p.TemplateId) && p.InitialLevel is null or >=0;
            if (p.InitialLevel!=null) return false;
            if (p.Type==26) return p.Amount==1 && wardrobe!=null;
            if (p.Type is 1 or 2 or 14) return p.TemplateId==0;
            return p.Type==4 && (fragments.ContainsKey(p.TemplateId) || ItemBagCatalog.TableFor(p.TemplateId)=="item_direct" ||
                ItemBagCatalog.TableFor(p.TemplateId)=="item_normal" && (extraItems.Contains(p.TemplateId) || ContainsItem(normal,item,p.TemplateId)));
        }
        // Preserve array order: the baseline submits the selected index minus one.
        Array.Sort(rules,(a,b)=>a.TemplateId.CompareTo(b.TemplateId));
        BoxPolicy? boxes=null;
        if (boxSource is { } sourceBoxes)
        {
            boxes=sourceBoxes.Deserialize<BoxPolicy>(ContentJson);
            var eligible=rules.Where(r=>r is {Mode:"fixedUnrestricted",LimitUse:false,DelayDays:null,DailyLimit:null,WardrobeRevision:null})
                .Select(r=>r.TemplateId).ToHashSet();
            if (boxes is not {Limit:>0,TemplateIds.Length:>0} || boxes.TemplateIds.Any(id=>!eligible.Remove(id)))
                throw new InvalidDataException("Unsupported, missing or repeated one-click box.");
            Array.Sort(boxes.TemplateIds);
        }
        var json=boxes==null ? JsonSerializer.SerializeToUtf8Bytes(rules)
            : JsonSerializer.SerializeToUtf8Bytes(new DirectDocument(rules,boxes));
        var revision=Convert.ToHexStringLower(SHA256.HashData(json));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','reviewed-direct-use');
            INSERT OR IGNORE INTO direct_use_rules VALUES($r,$rules);
            INSERT INTO active_config VALUES('direct_use',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$rules",System.Text.Encoding.UTF8.GetString(json)));
    }

    public (string Revision,Dictionary<int,DirectUseRule> Rules)? DirectUse()
    {
        var result=DirectUseWithBoxes();
        return result is { } policy ? (policy.Revision,policy.Rules) : null;
    }

    public (string Revision,Dictionary<int,DirectUseRule> Rules,BoxPolicy? Boxes)? DirectUseWithBoxes()
    {
        using var db=catalog.Open();
        using var tx=db.BeginTransaction(deferred:true);
        return ReadActiveDirect(db,tx);
    }

    private static (string Revision,Dictionary<int,DirectUseRule> Rules,BoxPolicy? Boxes)? ReadActiveDirect(
        SqliteConnection db,SqliteTransaction tx)
    {
        using var query=Command(db,tx,"""
            SELECT revision_id,rules_json FROM direct_use_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='direct_use')
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var revision=row.GetString(0);
        var json=row.GetString(1);
        row.Close();
        var doc=ReadDirect(json);
        if (doc.Rules.Any(r=>r.WardrobeRevision!=null || r.Rewards.Any(p=>p.Type==26)))
        {
            if (ReadWardrobe(db,tx)?.Revision is not string parent || AppearanceRevision(json)!=revision ||
                doc.Rules.Any(r=>r.Rewards.Any(p=>p.Type==26) && r.WardrobeRevision!=parent))
                throw new InvalidDataException("Stale or changed direct fashion catalog.");
        }
        return (revision,doc.Rules.ToDictionary(r=>r.TemplateId),doc.Boxes);
    }
}
