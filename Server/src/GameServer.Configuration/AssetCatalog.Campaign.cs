using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    private static void ImportCampaign(SqliteConnection db, SqliteTransaction tx, string directory,
        JsonElement section, SqliteConnection normal, SqliteConnection item,IReadOnlySet<int> extraItems)
    {
        var rules=section.Deserialize<CampaignRules>(JsonSerializerOptions.Web);
        if (rules?.Chapters is not {Length:>0}) throw new InvalidDataException("Missing chapters.");
        if (rules.SweepItemId is int ticket && (ticket<=0 || ItemBagCatalog.TableFor(ticket)==null ||
            !extraItems.Contains(ticket) && !ContainsItem(normal,item,ticket)))
            throw new InvalidDataException("Invalid campaign sweep item.");
        using var copy=Reference(directory,"copy.db");
        using var elite=Reference(directory,"copy_small.db");
        var ordinary=Ids(copy,"SELECT id FROM copy WHERE id>0 AND copy_type='1'");
        var special=Ids(elite,"SELECT id FROM copy_elite WHERE id>0");
        var available=Ids(copy,"SELECT id FROM strongh WHERE id>0");
        var chapters=new HashSet<int>();
        var stages=new HashSet<int>();
        foreach (var chapter in rules.Chapters)
        {
            if (chapter==null || !chapters.Add(chapter.Id) || chapter.Level<0 || chapter.PeakForce<0 ||
                chapter.Stages is not {Length:>0} || chapter.Kind is not (1 or 2) ||
                !(chapter.Kind==1 ? ordinary : special).Contains(chapter.Id))
                throw new InvalidDataException("Invalid campaign chapter.");
            foreach (var stage in chapter.Stages)
                if (stage==null || !stages.Add(stage.Id) || !available.Contains(stage.Id) || stage.Limit<1 ||
                    stage.MaxStars is <1 or >3 || stage.WinCost<0 || stage.NormalPlayerReward<0 ||
                    stage.RequiredLevel<0 || stage.EntryCost is int entry &&
                        (entry<0 || stage.WinCost is not int win || entry>win))
                    throw new InvalidDataException("Invalid campaign stage.");
            if (chapter.Scores is { } scores &&
                (scores.Length is <1 or >3 || scores[0]<=0 || !scores.SequenceEqual(scores.Distinct().Order()) ||
                    scores[^1]>chapter.Stages.Sum(s=>s.MaxStars??3)))
                throw new InvalidDataException("Invalid chapter score thresholds.");
        }
        if (!chapters.IsSupersetOf([1000,1001,2001]))
            throw new InvalidDataException("Missing initial campaign chapters.");
        var byId=rules.Chapters.ToDictionary(c=>c.Id);
        var visiting=new HashSet<int>();
        var done=new HashSet<int>();
        void Visit(int id)
        {
            if (done.Contains(id)) return;
            if (!visiting.Add(id) || !byId.TryGetValue(id,out var chapter))
                throw new InvalidDataException("Invalid campaign prerequisite.");
            var requires=chapter.Requires??[];
            if (requires.Distinct().Count()!=requires.Length) throw new InvalidDataException("Repeated prerequisite.");
            foreach (var prior in requires) Visit(prior);
            visiting.Remove(id);
            done.Add(id);
        }
        foreach (var chapter in rules.Chapters)
        {
            Visit(chapter.Id);
            if ((chapter.Opens??[]).Any(id=>!chapters.Contains(id) || id==chapter.Id) ||
                chapter.Stages.Any(stage=>(stage.Opens??[]).Any(id=>!stages.Contains(id) || id==stage.Id)))
                throw new InvalidDataException("Unknown campaign unlock destination.");
        }
        int last=2;
        foreach (var milestone in rules.Milestones??[])
        {
            if (milestone==null || milestone.Chapters<=last || milestone.Chapters>ordinary.Count ||
                milestone.Icon<1 || ItemBagCatalog.TableFor(milestone.ItemId)==null ||
                !ContainsItem(normal,item,milestone.ItemId))
                throw new InvalidDataException("Invalid fresher reward.");
            last=milestone.Chapters;
        }
        // Never sort stage lists. Their ordinal is the meaning of pass_strongh.
        Array.Sort(rules.Chapters,(a,b)=>a.Id.CompareTo(b.Id));
        // Ticket changes must not invalidate pass_strongh, historical scores or teams.
        var json=JsonSerializer.SerializeToUtf8Bytes(rules with {SweepItemId=null});
        var revision=Convert.ToHexStringLower(SHA256.HashData(json));
        var sweep=SweepRevision(revision,rules.SweepItemId);
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','campaign');
            INSERT OR IGNORE INTO campaign_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('campaign',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            INSERT OR IGNORE INTO catalog_revisions VALUES($s,'1.4.4199','campaign-sweep');
            INSERT OR IGNORE INTO campaign_sweep_rules VALUES($s,$r,$ticket);
            INSERT INTO active_config VALUES('campaign_sweep',$s)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(json)),
                ("$s",sweep),("$ticket",(object?)rules.SweepItemId??DBNull.Value));
        using var check=Command(db,tx,"""
            SELECT 1 FROM campaign_sweep_rules WHERE revision_id=$s AND campaign_revision=$r AND ticket_id IS $ticket
            """,("$s",sweep),("$r",revision),("$ticket",(object?)rules.SweepItemId??DBNull.Value));
        if (check.ExecuteScalar()==null) throw new InvalidDataException("Conflicting sweep revision.");
    }

    private static string SweepRevision(string campaign,int? sweepItemId)=>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {campaign,sweepItemId})));

    public (string Revision, CampaignRules Rules)? Campaign()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT c.revision_id,c.rules_json,h.revision_id,s.ticket_id,s.campaign_revision
            FROM campaign_rules c
            LEFT JOIN active_config h ON h.feature='campaign_sweep'
            LEFT JOIN campaign_sweep_rules s ON s.revision_id=h.revision_id
            WHERE c.revision_id=(SELECT revision_id FROM active_config WHERE feature='campaign')
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var revision=row.GetString(0);
        var rules=JsonSerializer.Deserialize<CampaignRules>(row.GetString(1))!;
        if (row.IsDBNull(2)) return (revision,rules); // Previous single-document catalogs.
        int? ticket=row.IsDBNull(3) ? null : row.GetInt32(3);
        var sweep=row.GetString(2);
        if (row.IsDBNull(4) || row.GetString(4)!=revision || sweep!=SweepRevision(revision,ticket))
            return (revision,rules with {SweepItemId=null});
        return (revision,rules with {SweepItemId=ticket,SweepRevision=sweep});
    }
}
