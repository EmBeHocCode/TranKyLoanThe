using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    private sealed record BattleRules(SkillDefinition[] Skills,BuffRule[] Buffs,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] PveDamageRules? Damage=null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? Grid=null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] HeroAttackTemplate[]? Heroes=null);

    private static IReadOnlyDictionary<int,int> MapPositions(int[]? grid)
    {
        var cells=BattlePositionPolicy.Cells;
        if (grid==null || grid.Length!=cells.Count || grid.Any(p=>p is <0 or >24) ||
            grid.Distinct().Count()!=cells.Count)
            throw new InvalidDataException("Expected six distinct 5x5 positions in FormationPanel order.");
        return cells.Zip(grid).ToDictionary(p=>p.First,p=>p.Second);
    }

    // Keep hashes of catalogs created before the optional numeric rage projection.
    private static readonly Lazy<JsonSerializerOptions> BattleJson = new(CreateBattleJson);
    private static JsonSerializerOptions CreateBattleJson()=>new(ContentJson) {
        TypeInfoResolver=new DefaultJsonTypeInfoResolver().WithAddedModifier(info=>
        {
            if (info.Type!=typeof(SkillDefinition)) return;
            foreach (var p in info.Properties)
                if (p.Name is "rageCost" or "channel" or "target" or "attack") p.ShouldSerialize=(_,v)=>v!=null;
        })
    };

    private static BattleRules ReadBattleRules(string json)
    {
        // Preserve read access to skill-only revisions written before buff support.
        return json.TrimStart().StartsWith('[')
            ? new BattleRules(JsonSerializer.Deserialize<SkillDefinition[]>(json,ContentJson)!,[])
            : JsonSerializer.Deserialize<BattleRules>(json,ContentJson)!;
    }

    // Groups may arrive in either order. Check the final heads in the same
    // transaction even when the import did not replace the battle catalog.
    private static void VerifyAttackPrototypes(SqliteConnection db,SqliteTransaction tx)
    {
        using var query=Command(db,tx,"""
            SELECT rules_json FROM battle_skill_rules JOIN active_config USING(revision_id)
            WHERE feature='battle_skills'
            """);
        if (query.ExecuteScalar() is not string json || ReadBattleRules(json).Heroes is not { } rows) return;
        var mapped=rows.ToDictionary(r=>r.TemplateId,r=>r.PrototypeId);
        void Check(int template,int prototype)
        {
            if (mapped.TryGetValue(template,out int known) && known!=prototype)
                throw new InvalidDataException("Hero attack prototype disagrees with another active catalog.");
        }
        using var links=Command(db,tx,"""
            SELECT target_id,prototype_id FROM fragment_rules JOIN active_config USING(revision_id)
            WHERE feature='fragments' AND kind='hero' AND prototype_id IS NOT NULL
            UNION ALL
            SELECT template_id,json_extract(definition_json,'$.prototypeId') FROM content_templates
            JOIN active_config USING(revision_id) WHERE feature='content' AND kind='hero'
            """);
        using (var reader=links.ExecuteReader())
            while (reader.Read()) Check(reader.GetInt32(0),reader.GetInt32(1));
        using var attrs=Command(db,tx,"""
            SELECT rules_json FROM attribute_rules JOIN active_config USING(revision_id) WHERE feature='attributes'
            """);
        if (attrs.ExecuteScalar() is string attributes)
            foreach (var (id,row) in JsonSerializer.Deserialize<AttributeRules>(attributes)!.Heroes)
                Check(id,row.PrototypeId);
        using var steps=Command(db,tx,"""
            SELECT rules_json FROM evolution_rules JOIN active_config USING(revision_id) WHERE feature='evolution'
            """);
        if (steps.ExecuteScalar() is string evolution)
            foreach (var row in JsonSerializer.Deserialize<EvolutionRule[]>(evolution)!)
            {
                Check(row.TemplateId,row.PrototypeId);
                if (row.NewTemplateId is int next) Check(next,row.PrototypeId);
            }
    }

    private static HeroAttackTemplate[] ReadHeroAttacks(JsonElement input,IReadOnlySet<int> heroes,
        IReadOnlyDictionary<int,int> authored,SkillDefinition[] skills)
    {
        HeroAttackTemplate[]? rows;
        try { rows=input.Deserialize<HeroAttackTemplate[]>(ContentJson); }
        catch (JsonException error) { throw new InvalidDataException("Invalid hero attacks.",error); }
        if (rows is not {Length:>0}) throw new InvalidDataException("Empty hero attack projection.");
        var types=skills.ToDictionary(s=>s.Id,s=>s.Type);
        var seen=new HashSet<int>();
        foreach (var row in rows)
        {
            if (row==null || !heroes.Contains(row.TemplateId) || !seen.Add(row.TemplateId) || row.PrototypeId<1 ||
                authored.TryGetValue(row.TemplateId,out int prototype) && prototype!=row.PrototypeId ||
                types.GetValueOrDefault(row.Common)!=2 || types.GetValueOrDefault(row.Angry)!=1 ||
                row.AwakeCommon is int common && types.GetValueOrDefault(common)!=2 ||
                row.AwakeAngry is int angry && types.GetValueOrDefault(angry)!=1)
                throw new InvalidDataException("Unknown hero, duplicate template, mismatched prototype or invalid attack type.");
        }
        return rows.OrderBy(r=>r.TemplateId).ToArray();
    }

    private static void ImportBattleSkills(SqliteConnection db,SqliteTransaction tx,string directory,JsonElement section,
        JsonElement root,IReadOnlySet<int> heroes,IReadOnlyDictionary<int,int> authored)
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
            if ((row.Trigger?.Target ?? row.Target) is { } target)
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
        var attacks=root.TryGetProperty("battleHeroes",out var bindings) ? ReadHeroAttacks(bindings,heroes,authored,rows) : null;
        PveDamageRules? damage=null;
        if (root.TryGetProperty("battleDamage",out var damageSection))
        {
            if (!Ids(combat,"SELECT id FROM battle_config WHERE id=1").Contains(1) ||
                !rows.Any(row=>row.Attack!=null && row.Target!=null))
                throw new InvalidDataException("Expected battle_config 1 and a direct skill with target.");
            try
            {
                damage=damageSection.Deserialize<PveDamageRules>(ContentJson)
                    ?? throw new InvalidDataException("Missing PvE damage configuration.");
                damage.Validate();
            }
            catch (Exception error) when (error is JsonException or ArgumentException)
            { throw new InvalidDataException("Invalid PvE damage configuration.",error); }
        }
        int[]? grid=null;
        if (root.TryGetProperty("battleGrid",out var gridSection))
        {
            if (damage==null) throw new InvalidDataException("Battle positions require matching damage rules.");
            try { grid=gridSection.Deserialize<int[]>(ContentJson); }
            catch (JsonException error) { throw new InvalidDataException("Invalid battle grid.",error); }
            MapPositions(grid);
        }
        BuffRule[] states=[];
        var stateIds=new HashSet<int>();
        if (root.TryGetProperty("battleBuffs",out var stateSection))
        {
            try { states=stateSection.Deserialize<BuffRule[]>(ContentJson)??[]; }
            catch (JsonException error) { throw new InvalidDataException("Invalid battle buffs.",error); }
            if (states.Length==0) throw new InvalidDataException("Empty battle buff projection.");
            var conditions=Ids(combat,"SELECT id FROM buff_condition WHERE id>0");
            var referenced=rows.SelectMany(r=>r.Before.Concat(r.After)).ToHashSet();
            var effects=new Dictionary<int,(int?,int?,int?,int?)>();
            foreach (var state in states)
            {
                if (state==null || !stateIds.Add(state.Id) || !referenced.Contains(state.Id) ||
                    !conditions.Contains(state.EffectState))
                    throw new InvalidDataException("Unknown, unreferenced or duplicate buff.");
                try { state.Validate(); }
                catch (ArgumentException error) { throw new InvalidDataException("Unsupported buff timing.",error); }
                var delta=(state.BanCommon,state.BanAngry,state.BanTrigger,state.Force);
                if (effects.TryGetValue(state.EffectState,out var other) && other!=delta)
                    throw new InvalidDataException("Conflicting buff condition.");
                effects[state.EffectState]=delta;
            }
            if (!referenced.SetEquals(stateIds)) throw new InvalidDataException("Missing buff definition.");
            if (states.Any(r=>r.SameCastType==2))
            {
                if (states.Any(r=>r.Prototype==null))
                    throw new InvalidDataException("Every potential replacement requires a prototype.");
                var ranked=states.Where(r=>r.SameCastType==2).Select(r=>(r.Prototype,Priority:r.Priority??0)).ToHashSet();
                if (states.Any(r=>r.BaseCount==null && ranked.Contains((r.Prototype,r.Priority??0))))
                    throw new InvalidDataException("Tied buff priorities require explicit counts.");
            }
        }
        using var previous=Command(db,tx,"""
            SELECT rules_json FROM battle_skill_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='battle_skills')
            """);
        if (previous.ExecuteScalar() is string json)
        {
            var old=ReadBattleRules(json);
            if (old.Grid!=null && grid==null) throw new InvalidDataException("Missing replacement battle grid.");
            if (old.Heroes!=null)
            {
                var next=attacks?.ToDictionary(r=>r.TemplateId);
                if (next==null || old.Heroes.Any(h=>!next.TryGetValue(h.TemplateId,out var n) ||
                    n.PrototypeId!=h.PrototypeId || h.AwakeCommon!=null && n.AwakeCommon==null ||
                    h.AwakeAngry!=null && n.AwakeAngry==null))
                    throw new InvalidDataException("Incomplete replacement hero attacks.");
            }
            if (old.Damage!=null && (damage==null || old.Skills.Where(s=>s.Attack!=null && s.Target!=null)
                .Any(s=>!rows.Any(r=>r.Id==s.Id && r.Attack!=null && r.Target!=null))))
                throw new InvalidDataException("Incomplete direct attack replacement.");
            if (old.Skills.Any(row=>!included.Contains(row.Id)) || old.Buffs.Any(row=>!stateIds.Contains(row.Id)))
                throw new InvalidDataException("Incomplete replacement skill catalog.");
        }
        // Only the outer lookup is unordered. Preserve duplicates and order within each definition.
        var ordered=rows.OrderBy(r=>r.Id).ToArray();
        var bytes=states.Length==0 && damage==null && attacks==null ? JsonSerializer.SerializeToUtf8Bytes(ordered,BattleJson.Value) :
            JsonSerializer.SerializeToUtf8Bytes(new BattleRules(ordered,states.OrderBy(r=>r.Id).ToArray(),damage,grid,attacks),BattleJson.Value);
        var revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','battle-skills');
            INSERT OR IGNORE INTO battle_skill_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('battle_skills',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(bytes)));
    }

    public (string Revision,IReadOnlyDictionary<int,SkillDefinition> Definitions,IReadOnlyDictionary<int,BuffRule> Buffs,
        PveDamageRules? Damage,IReadOnlyDictionary<int,int>? Grid,
        IReadOnlyDictionary<int,HeroAttackTemplate>? Heroes)? BattleSkills(string? revision=null)
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM battle_skill_rules
            WHERE revision_id=COALESCE($revision,(SELECT revision_id FROM active_config WHERE feature='battle_skills'))
            """,("$revision",(object?)revision??DBNull.Value));
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var bytes=System.Text.Encoding.UTF8.GetBytes(row.GetString(1));
        var actual=Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (actual!=row.GetString(0)) throw new InvalidDataException("Battle skill revision does not match stored rules.");
        var values=ReadBattleRules(row.GetString(1));
        return (actual,values.Skills.ToDictionary(rule=>rule.Id),values.Buffs.ToDictionary(rule=>rule.Id),values.Damage,
            values.Grid==null ? null : MapPositions(values.Grid),values.Heroes?.ToDictionary(h=>h.TemplateId));
    }
}
