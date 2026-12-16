using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    // ActivityGrowUpItem selects by open_lv and claims by lv. Only reviewed
    // activity 2 data may enter this catalog, never a client-supplied bundle.
    private static void ImportGrowth(SqliteConnection db, SqliteTransaction tx, string directory,
        JsonElement source, SqliteConnection normal, SqliteConnection item, HashSet<int> heroes,
        HashSet<int> arms, SortedDictionary<int,FragmentRule> links,HashSet<int> extraItems,Dictionary<int,int> prototypes)
    {
        using var activity=Reference(directory,"activity.db");
        var ids=Ids(activity,"SELECT id FROM activity_grow_up WHERE id>0");
        var rules=source.Deserialize<GrowthRules>(new JsonSerializerOptions(JsonSerializerOptions.Web)
            { AllowDuplicateProperties=false, UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow });
        if (rules is not { NodeId:>0, Cutoff:not null, Rows.Length:24 } ||
            ids.Count!=24 || !Ids(activity,"SELECT id FROM activity WHERE id=2").Contains(2) ||
            (rules.Cutoff!="" && !ValidTime(rules.Cutoff)))
            throw new InvalidDataException("Invalid activity 2 configuration.");
        var levels=new HashSet<int>();
        foreach (var row in rules.Rows)
        {
            if (row is null || !ids.Remove(row.Id) || row.OpenLevel<0 || row.Level<1 || !levels.Add(row.Level))
                throw new InvalidDataException("Unknown or repeated growth tier.");
            Validate(row.Reward);
            if (rules.Cutoff!="" || row.RewardAfter!=null) Validate(row.RewardAfter);
        }

        var prizes=rules.Rows.SelectMany(r=>r.Reward.Concat(r.RewardAfter??[])).ToArray();
        var frameIds=prizes.Where(p=>p.Type==35).Select(p=>p.TemplateId).ToHashSet();
        if (rules.ActivityFrames is { } frames)
        {
            using var reference=Reference(directory,"avatar_box.db");
            var idsInDb=Ids(reference,"SELECT id FROM avatar_box WHERE id>0");
            foreach (var frame in frames)
            {
                if (frame is not { FrameClass:3 } || !frameIds.Remove(frame.Id) || !idsInDb.Contains(frame.Id))
                    throw new InvalidDataException("Unknown, repeated or non-activity frame.");
                if (frame.Recycle is not { } recycle) continue;
                Validate(recycle);
                if (recycle.Any(p=>p.ExpireTime!=null)) throw new InvalidDataException("Unverified timed recycle.");
                if (recycle.Any(p=>p.Type switch {
                    1 or 2 or 14 => p.TemplateId!=0,
                    4 => arms.Contains(p.TemplateId) || (ItemBagCatalog.TableFor(p.TemplateId)==null && !links.ContainsKey(p.TemplateId)),
                    _ => true }))
                    throw new InvalidDataException("Unverified frame recycling outcome.");
            }
            Array.Sort(frames,(a,b)=>a.Id.CompareTo(b.Id));
        }

        void Validate(GrowthPrize[]? rewards)
        {
            if (rewards is not {Length:>0}) throw new InvalidDataException("Missing growth bundle.");
            var seen=new HashSet<(int,int)>();
            foreach (var prize in rewards)
            {
                if (prize is null || prize.Type<=0 || prize.Amount<=0 || prize.TemplateId<0 ||
                    !seen.Add((prize.Type,prize.TemplateId)) || (prize.Type!=5 && prize.PrototypeId!=null))
                    throw new InvalidDataException("Invalid growth grant.");
                int id=prize.TemplateId;
                if (prize.ExpireTime!=null && (prize.Type!=4 || ItemBagCatalog.TableFor(id)!="item_direct" ||
                    prize.ExpireTime is <=0 or >253402300799))
                    throw new InvalidDataException("An absolute expiry requires a direct item.");
                if (prize.Type==35 && (id<=0 || prize.Amount!=1))
                    throw new InvalidDataException("A frame grant requires a single frame ID.");
                if (prize.InitialLevel!=null && (prize.Type!=4 || !arms.Contains(id) || prize.InitialLevel<0))
                    throw new InvalidDataException("An initial equipment level requires a known arm reward.");
                if (prize.Type==5 && (!heroes.Contains(id) || prize.PrototypeId is not >0 || prize.Amount>1000 ||
                    prototypes.TryGetValue(id,out var expected) && expected!=prize.PrototypeId))
                    throw new InvalidDataException("Unverified hero grant.");
                if (prize.Type==4)
                {
                    if (arms.Contains(id))
                    {
                        if (prize.Amount>1000) throw new InvalidDataException("Invalid arm quantity.");
                    }
                    else if (ItemBagCatalog.TableFor(id)!=null && !extraItems.Contains(id) && !ContainsItem(normal,item,id))
                        throw new InvalidDataException("Unknown stack reward.");
                    else if (id<=0) throw new InvalidDataException("Missing reward template.");
                }
            }
        }
        // Do not silently lose reviewed grant levels when a new projection
        // contains only the original three-column reward tuples.
        using var previous=Command(db,tx,"""
            SELECT rules_json FROM growth_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='growth')
            """);
        if (previous.ExecuteScalar() is string prior)
        {
            var old=JsonSerializer.Deserialize<GrowthCatalog>(prior)!;
            foreach (var frame in old.Rules.ActivityFrames??[])
                if (prizes.Any(p=>p.Type==35 && p.TemplateId==frame.Id) &&
                    rules.ActivityFrames?.Any(f=>f.Id==frame.Id && (frame.Recycle==null || f.Recycle!=null))!=true)
                    throw new InvalidDataException("Missing reviewed activity frame rule.");
            foreach (var tier in rules.Rows)
            {
                var existing=old.Rules.Rows.SingleOrDefault(t=>t.Id==tier.Id);
                CheckGrantLevels(existing?.Reward,tier.Reward);
                CheckGrantLevels(existing?.RewardAfter,tier.RewardAfter);
            }
        }
        static void CheckGrantLevels(GrowthPrize[]? previous, GrowthPrize[]? incoming)
        {
            foreach (var p in incoming ?? [])
                if (previous?.Any(old=>old.Type==p.Type && old.TemplateId==p.TemplateId &&
                    ((p.InitialLevel==null && old.InitialLevel!=null) || (p.ExpireTime==null && old.ExpireTime!=null)))==true)
                    throw new InvalidDataException("Missing reviewed growth metadata.");
        }
        // Determine supported templates using the real index, not client tags.
        var supported=prizes.Concat((rules.ActivityFrames??[]).SelectMany(f=>f.Recycle??[]))
            .Where(r=>r.Type==4).Select(r=>r.TemplateId).Distinct()
            .Where(id=>arms.Contains(id)||links.ContainsKey(id)||ItemBagCatalog.TableFor(id)!=null)
            .Order().ToDictionary(id=>id,id=>arms.Contains(id)?"equipment":"item");
        Array.Sort(rules.Rows,(a,b)=>a.Id.CompareTo(b.Id));
        var json=JsonSerializer.SerializeToUtf8Bytes(new GrowthCatalog(rules,supported));
        var revision=Convert.ToHexStringLower(SHA256.HashData(json));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','activity-grow-up');
            INSERT OR IGNORE INTO growth_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('growth',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(json)));
    }

    public static bool ValidTime(string? value) =>
        DateTime.TryParseExact(value,"yyyyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out _);

    public (string Revision,GrowthCatalog Catalog)? Growth()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM growth_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='growth')
            """);
        using var row=query.ExecuteReader();
        return row.Read() ? (row.GetString(0),JsonSerializer.Deserialize<GrowthCatalog>(row.GetString(1))!) : null;
    }
}

public sealed record GrowthCatalog(GrowthRules Rules, Dictionary<int,string> Items);
