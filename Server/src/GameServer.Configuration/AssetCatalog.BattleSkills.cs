using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Battle;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    private static void ImportBattleSkills(SqliteConnection db,SqliteTransaction tx,string directory,JsonElement section)
    {
        SkillDefinition[]? rows;
        try { rows=section.Deserialize<SkillDefinition[]>(ContentJson); }
        catch (JsonException error) { throw new InvalidDataException("Invalid battle skills.",error); }
        if (rows is not {Length:>0}) throw new InvalidDataException("Empty skill projection.");
        using var source=Reference(directory,"skill.db");
        using var combat=Reference(directory,"fightBaseData.db");
        var skills=Ids(source,"SELECT id FROM skill WHERE id>0");
        var buffs=Ids(combat,"SELECT id FROM buffer WHERE id>0");
        var targets=Ids(combat,"SELECT id FROM target WHERE id>0");
        var targetRules=new Dictionary<int,string>();
        var included=new HashSet<int>();
        foreach (var row in rows)
        {
            if (row==null || !included.Add(row.Id) || !skills.Contains(row.Id))
                throw new InvalidDataException("Unknown or repeated skill.");
            try { row.Validate(); }
            catch (ArgumentException error) { throw new InvalidDataException("Unsupported skill definition.",error); }
            if (row.Before.Concat(row.After).Any(id=>!buffs.Contains(id)))
                throw new InvalidDataException("Unknown skill buffer.");
            if (row.Trigger?.Target is { } target)
            {
                var value=JsonSerializer.Serialize(target,ContentJson);
                if (!targets.Contains(target.Id) ||
                    targetRules.TryGetValue(target.Id,out var known) && known!=value)
                    throw new InvalidDataException("Unknown or conflicting target definition.");
                targetRules[target.Id]=value;
            }
        }
        if (rows.Any(row=>row.Children.Any(id=>!included.Contains(id))))
            throw new InvalidDataException("Missing child skill.");
        using var previous=Command(db,tx,"""
            SELECT rules_json FROM battle_skill_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='battle_skills')
            """);
        if (previous.ExecuteScalar() is string json &&
            JsonSerializer.Deserialize<SkillDefinition[]>(json,ContentJson)!.Any(row=>!included.Contains(row.Id)))
            throw new InvalidDataException("Incomplete replacement skill catalog.");
        // Only the outer lookup is unordered. Preserve duplicates and order within each definition.
        var bytes=JsonSerializer.SerializeToUtf8Bytes(rows.OrderBy(r=>r.Id).ToArray(),ContentJson);
        var revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','battle-skills');
            INSERT OR IGNORE INTO battle_skill_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('battle_skills',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(bytes)));
    }

    public (string Revision,IReadOnlyDictionary<int,SkillDefinition> Definitions)? BattleSkills()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM battle_skill_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='battle_skills')
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var values=JsonSerializer.Deserialize<SkillDefinition[]>(row.GetString(1),ContentJson)!;
        return (row.GetString(0),values.ToDictionary(rule=>rule.Id));
    }
}
