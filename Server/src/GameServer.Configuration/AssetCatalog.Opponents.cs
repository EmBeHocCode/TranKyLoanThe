using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    // This is the first displayed team, never a claim about wave order or combat stats.
    private static void ImportOpponents(SqliteConnection db,SqliteTransaction tx,string directory,JsonElement section)
    {
        StageOpponents[]? rows;
        try { rows=section.Deserialize<StageOpponents[]>(ContentJson); }
        catch (JsonException error) { throw new InvalidDataException("Invalid opponent projection.",error); }
        if (rows is not {Length:>0}) throw new InvalidDataException("No projected teams.");
        using var head=Command(db,tx,"""
            SELECT revision_id FROM active_config WHERE feature='campaign'
            """);
        if (head.ExecuteScalar() is not string campaign) throw new InvalidDataException("Missing campaign revision.");
        using var stagesQuery=Command(db,tx,"SELECT rules_json FROM campaign_rules WHERE revision_id=$r",("$r",campaign));
        var rules=JsonSerializer.Deserialize<CampaignRules>((string)stagesQuery.ExecuteScalar()!)!;
        var stages=rules.Chapters.SelectMany(c=>c.Stages).Select(s=>s.Id).ToHashSet();
        using var team=Reference(directory,"team.db");
        using var monster=Reference(directory,"monster.db");
        using var skill=Reference(directory,"skill.db");
        var teams=Ids(team,"SELECT id FROM team WHERE id>0");
        // 4199 includes ten- and eleven-digit monster IDs. Keep the full SQLite key.
        var monsters=new HashSet<long>();
        using (var command=Command(monster,null,"SELECT id FROM monster WHERE id>0"))
        using (var reader=command.ExecuteReader())
            while (reader.Read()) monsters.Add(reader.GetInt64(0));
        var prototypes=Ids(monster,"SELECT id FROM monster_tmpl WHERE id>0");
        var skills=Ids(skill,"SELECT id FROM skill WHERE id>0");
        var seen=new HashSet<int>();
        var rosters=new Dictionary<int,OpponentSlot[]>();
        var references=new Dictionary<long,int>();
        var attacks=new Dictionary<int,(int,int)>();
        foreach (var entry in rows)
        {
            if (entry==null || !stages.Contains(entry.StageId) || !seen.Add(entry.StageId) ||
                !teams.Contains(entry.TeamId) || entry.Members is not {Length:>=1 and <=6})
                throw new InvalidDataException("Unknown stage, team or invalid lineup size.");
            var positions=new HashSet<int>();
            foreach (var member in entry.Members)
            {
                if (member==null || !BattlePositionPolicy.Cells.Contains(member.Position) ||
                    !positions.Add(member.Position) || !monsters.Contains(member.MonsterId) ||
                    !prototypes.Contains(member.PrototypeId) || !skills.Contains(member.CommonSkill) ||
                    !skills.Contains(member.AngrySkill))
                    throw new InvalidDataException("Invalid monster, prototype, position or skill.");
                var pair=(member.CommonSkill,member.AngrySkill);
                if (references.TryGetValue(member.MonsterId,out var prototype) && prototype!=member.PrototypeId ||
                    attacks.TryGetValue(member.PrototypeId,out var existing) && existing!=pair)
                    throw new InvalidDataException("Conflicting monster or prototype.");
                references[member.MonsterId]=member.PrototypeId;
                attacks[member.PrototypeId]=pair;
            }
            if (rosters.TryGetValue(entry.TeamId,out var lineup) && !entry.Members.SequenceEqual(lineup))
                throw new InvalidDataException("Conflicting team roster.");
            rosters[entry.TeamId]=entry.Members;
        }
        using var prior=Command(db,tx,"""
            SELECT stage_id FROM campaign_opponents WHERE campaign_revision=$r AND
                revision_id=(SELECT revision_id FROM active_config WHERE feature='campaign_opponents')
            """,("$r",campaign));
        using (var reader=prior.ExecuteReader())
            while (reader.Read())
                if (!seen.Contains(reader.GetInt32(0))) throw new InvalidDataException("Incomplete opponent replacement.");
        Array.Sort(rows,(a,b)=>a.StageId.CompareTo(b.StageId));
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {campaign,rows},ContentJson);
        string revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','campaign-opponents')",("$r",revision));
        foreach (var entry in rows)
            Execute(db,tx,"INSERT OR IGNORE INTO campaign_opponents VALUES($r,$c,$s,$t,$m)",
                ("$r",revision),("$c",campaign),("$s",entry.StageId),("$t",entry.TeamId),
                ("$m",JsonSerializer.Serialize(entry.Members,ContentJson)));
        Execute(db,tx,"""
            INSERT INTO active_config VALUES('campaign_opponents',$r)
              ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id
            """,("$r",revision));
    }

    public OpponentView? Opponents(int stageId,string campaign)
    {
        using var db=catalog.Open();
        using var command=Command(db,null,"""
            SELECT revision_id,team_id,members_json FROM campaign_opponents
            WHERE stage_id=$s AND campaign_revision=$c AND
                campaign_revision=(SELECT revision_id FROM active_config WHERE feature='campaign') AND
                revision_id=(SELECT revision_id FROM active_config WHERE feature='campaign_opponents')
            """,("$s",stageId),("$c",campaign));
        using var row=command.ExecuteReader();
        if (!row.Read()) return null;
        var slots=JsonSerializer.Deserialize<OpponentSlot[]>(row.GetString(2),ContentJson)!;
        return new OpponentView(campaign,row.GetString(0),new StageOpponents(stageId,row.GetInt32(1),slots));
    }
}
