using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed record FragmentCatalog(string? Revision, IReadOnlyDictionary<int, FragmentRule> Rules);

public sealed partial class AssetCatalog(SqliteDatabase catalog)
{
    // Import only visible columns. Never inspect the packed babeltime payload.
    private static SqliteConnection Reference(string directory, string file)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, file), Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        db.Open();
        return db;
    }

    public void Initialize(string? directory, string? verifiedRules = null, string? contentPath=null, bool testing=false,
        string? rulesSha256=null)
    {
        if (rulesSha256!=null && verifiedRules==null) throw new InvalidDataException("Missing pinned gameplay rules.");
        using var db = catalog.Open();
        using var tx = db.BeginTransaction(deferred: false);
        Execute(db, tx, CatalogSql.Read("catalog.sql"));
        Execute(db, tx, CatalogSql.Read("asset-policy.sql"));
        Execute(db, tx, CatalogSql.Read("content.sql"));
        if (contentPath!=null && directory==null)
            throw new InvalidDataException("New content requires the reference template indexes.");
        var content=LoadContent(db,tx,contentPath,testing,out var contentRevision);
        void Commit()
        {
            if (verifiedRules!=null || contentPath!=null) VerifyAttackPrototypes(db,tx);
            if (verifiedRules!=null) _=ReadActiveDirect(db,tx);
            tx.Commit();
            ContentRevision=contentRevision;
        }
        if (directory != null)
        {
            using var item = Reference(directory, "item.db");
            using var hero = Reference(directory, "hero.db");
            using var normal = Reference(directory, "item_normal.db");
            var rules = new SortedDictionary<int, FragmentRule>();
            var heroes = Ids(hero, "SELECT id FROM hero WHERE id>0");
            var arms = Ids(item, "SELECT id FROM item_arm WHERE id>0");
            var fragments = Ids(normal, "SELECT id FROM item_normal WHERE id>0 AND type='12'");
            ReadLinks("SELECT id,composit_hero_id FROM item_soul WHERE id>0", "hero", heroes);
            ReadLinks("SELECT id,composit_id FROM item_fragment WHERE id>0", "equipment", arms);
            var extraItems=new HashSet<int>();
            var prototypes=new Dictionary<int,int>();
            var extraGear=new HashSet<int>();
            foreach (var row in content)
            {
                int id=row.TemplateId;
                if (row.Kind=="hero" && heroes.Add(id)) prototypes.Add(id,row.PrototypeId!.Value);
                else if (row.Kind=="equipment" && arms.Add(id)) extraGear.Add(id);
                else if (row.Kind=="item" && !ContainsItem(normal,item,id)) extraItems.Add(id);
                else throw new InvalidDataException("Content collides with baseline.");
            }
            if (rules.Count != 212 || rules.Values.Count(r => r.Kind == "hero") != 160)
                throw new InvalidDataException("Unexpected 1.4.4199 fragment index.");

            // A trusted local projection only. No HTTP endpoint accepts catalog input.
            HashSet<string>? families = null;
            if (verifiedRules != null)
            {
                var bytes=File.ReadAllBytes(verifiedRules);
                if (rulesSha256!=null && !string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),rulesSha256,
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Gameplay input changed after review.");
                using var input = JsonDocument.Parse(bytes);
                var root = input.RootElement;
                if (rulesSha256!=null && (!root.TryGetProperty("origin",out var origin) ||
                    origin.GetString() is not ("authored" or "baseline")))
                    throw new InvalidDataException("Unreviewed gameplay rules.");
                if (root.TryGetProperty("error",out _) || root.GetProperty("version").GetString() != "1.4.4199")
                    throw new InvalidDataException("Mismatched gameplay config version.");
                if (root.TryGetProperty("fragmentGroups",out var selected))
                {
                    families = new(StringComparer.Ordinal);
                    foreach (var entry in selected.EnumerateArray())
                    {
                        var kind = entry.GetString();
                        if (kind is not ("hero" or "equipment" or "item") || !families.Add(kind))
                            throw new InvalidDataException("Unknown or repeated recipe family.");
                    }
                    if (families.Count==0 || !root.TryGetProperty("fragments",out _))
                        throw new InvalidDataException("Declared recipe families require rows.");
                }
                if (root.TryGetProperty("defaultFashion",out var fashion))
                    ImportDefaultFashion(db,tx,directory,hero,fashion);
                if (root.TryGetProperty("wardrobe",out var wardrobe))
                {
                    if (!root.TryGetProperty("defaultFashion",out _))
                        throw new InvalidDataException("Wardrobe requires matching protagonist defaults.");
                    ImportWardrobe(db,tx,directory,wardrobe);
                }
                else if (root.TryGetProperty("defaultFashion",out _))
                    _=ReadWardrobe(db,tx);
                if (root.TryGetProperty("fashionStrength",out var strength))
                {
                    if (!root.TryGetProperty("wardrobe",out _))
                        throw new InvalidDataException("Fashion costs require a matching wardrobe.");
                    ImportStrength(db,tx,normal,strength);
                }
                else if (root.TryGetProperty("wardrobe",out _))
                    _=ReadStrength(db,tx);
                if (root.TryGetProperty("brightBook",out var book))
                {
                    if (!root.TryGetProperty("wardrobe",out _))
                        throw new InvalidDataException("Bright Book requires a matching wardrobe.");
                    ImportBrightBook(db,tx,directory,book);
                }
                else if (root.TryGetProperty("wardrobe",out _))
                    _=ReadBrightBook(db,tx);
                if (root.TryGetProperty("bags",out var bagRules))
                    ImportBags(db,tx,directory,bagRules);
                if (root.TryGetProperty("recruitment",out var recruitment))
                    ImportRecruitment(db,tx,directory,recruitment,normal,item,extraItems);
                if (root.TryGetProperty("campaign",out var campaign))
                    ImportCampaign(db,tx,directory,campaign,normal,item,extraItems);
                if (root.TryGetProperty("campaignOpponents",out var opponents))
                    ImportOpponents(db,tx,directory,opponents);
                if (root.TryGetProperty("battleSkills",out var skills))
                    ImportBattleSkills(db,tx,directory,skills,root,heroes,prototypes);
                else if (root.TryGetProperty("battleBuffs",out _) || root.TryGetProperty("battleDamage",out _) ||
                    root.TryGetProperty("battleGrid",out _) || root.TryGetProperty("battleHeroes",out _))
                    throw new InvalidDataException("Battle modifiers require their matching skill projection.");
                if (root.TryGetProperty("directUse",out var useRules))
                    ImportDirectUse(db,tx,normal,item,useRules,heroes,arms,rules,extraItems,prototypes,
                        root.TryGetProperty("oneClickBoxes",out var boxes) ? boxes : null);
                else if (root.TryGetProperty("oneClickBoxes",out _))
                    throw new InvalidDataException("Box preview requires matching direct use rules.");
                if (root.TryGetProperty("itemSales",out var sales))
                    ImportSales(db,tx,normal,item,sales,extraItems);
                if (root.TryGetProperty("growth",out var growth))
                    ImportGrowth(db,tx,directory,growth,normal,item,heroes,arms,rules,extraItems,prototypes);
                if (root.TryGetProperty("evolution",out var evolution))
                    ImportEvolution(db,tx,directory,evolution,normal,item,heroes);
                if (root.TryGetProperty("attributes",out var attributes))
                    ImportAttributes(db,tx,directory,attributes,heroes,arms);
                if (root.TryGetProperty("equipment",out var equipment))
                {
                    var types = equipment.Deserialize<EquipmentRule[]>(JsonSerializerOptions.Web)
                        ?? throw new InvalidDataException("Missing equipment catalog.");
                    if (types.Length == 0 || types.Select(x=>x.TemplateId).Distinct().Count() != types.Length ||
                        types.Any(x=>!arms.Contains(x.TemplateId) || extraGear.Contains(x.TemplateId) || x.Type is <1 or >4 ||
                            x.IfExp is not (0 or 1) || x.IfNotEquip is not (0 or 1)))
                        throw new InvalidDataException("Invalid standard equipment rules.");
                    var key = Convert.ToHexStringLower(SHA256.HashData(
                        JsonSerializer.SerializeToUtf8Bytes(types.OrderBy(x=>x.TemplateId))));
                    Execute(db,tx,"INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','item-arm')",("$r",key));
                    foreach (var arm in types)
                        Execute(db,tx,"INSERT OR IGNORE INTO equipment_rules VALUES($r,$id,$type,$allowed)",
                            ("$r",key),("$id",arm.TemplateId),("$type",arm.Type),
                            ("$allowed",arm.IfExp==0 && arm.IfNotEquip==0 ? 1 : 0));
                    using var missing = Command(db,tx,"""
                        SELECT template_id FROM equipment_rules WHERE revision_id=(
                            SELECT revision_id FROM active_config WHERE feature='equipment')
                        EXCEPT SELECT template_id FROM equipment_rules WHERE revision_id=$r
                        """,("$r",key));
                    if (missing.ExecuteScalar()!=null) throw new InvalidDataException("Incomplete equipment rule set.");
                    Execute(db,tx,"""
                        INSERT INTO active_config VALUES('equipment',$r)
                        ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id
                        """,("$r",key));
                }
                if (root.TryGetProperty("refinement",out var refinement))
                    ImportRefinement(db,tx,directory,normal,refinement,arms);
                if (root.TryGetProperty("reinforcement",out var reinforcement))
                    ImportReinforcement(db,tx,directory,reinforcement,arms);
                if (root.TryGetProperty("levels",out var levels))
                {
                    ImportLevels(db,tx,levels,heroes);
                    var items = levels.GetProperty("itemExp").EnumerateObject();
                    if (items.Any(x => !int.TryParse(x.Name,out int tid) || !extraItems.Contains(tid) && !ContainsItem(normal,item,tid)))
                        throw new InvalidDataException("Unknown EXP material.");
                }
                // Independent reviewed groups never replace a previously active fragment policy.
                if (!root.TryGetProperty("fragments",out _) &&
                    (root.TryGetProperty("defaultFashion",out _) ||
                     root.TryGetProperty("bags",out _) || root.TryGetProperty("recruitment",out _) ||
                     root.TryGetProperty("levels",out _) || root.TryGetProperty("directUse",out _) ||
                     root.TryGetProperty("reinforcement",out _) || root.TryGetProperty("refinement",out _) ||
                     root.TryGetProperty("equipment",out _) || root.TryGetProperty("growth",out _) ||
                     root.TryGetProperty("campaign",out _) || root.TryGetProperty("campaignOpponents",out _) ||
                     root.TryGetProperty("battleSkills",out _) || root.TryGetProperty("itemSales",out _) ||
                     root.TryGetProperty("evolution",out _) || root.TryGetProperty("attributes",out _)))
                {
                    using var active = Command(db,tx,"SELECT 1 FROM active_config WHERE feature='fragments'");
                    if (active.ExecuteScalar()!=null)
                    {
                        Commit();
                        return;
                    }
                }
                else
                {
                    var seen = new HashSet<int>();
                    foreach (var row in root.GetProperty("fragments").EnumerateArray())
                    {
                        var rule = row.Deserialize<FragmentRule>(JsonSerializerOptions.Web)
                            ?? throw new InvalidDataException("Missing recipe.");
                        if (families!=null && !families.Contains(rule.Kind))
                            throw new InvalidDataException("Recipe outside declared family.");
                        if (!seen.Add(rule.SourceId) || rule.Required is not > 0 || rule.TargetId < 1 ||
                            rule.TargetId == rule.SourceId || (rule.Kind == "hero" && rule.PrototypeId is not > 0) ||
                            (rule.Kind != "hero" && rule.PrototypeId != null) ||
                            (rule.InitialLevel!=null && (rule.Kind!="equipment" || rule.InitialLevel<0)))
                            throw new InvalidDataException("Invalid recipe metadata.");
                        if (rule.Kind == "item")
                        {
                            if (!fragments.Contains(rule.SourceId) || ItemBagCatalog.TableFor(rule.TargetId) == null ||
                                !ContainsItem(normal, item, rule.TargetId))
                                throw new InvalidDataException("Unknown normal fragment product.");
                        }
                        else if (!rules.TryGetValue(rule.SourceId, out var link) || link.TargetId != rule.TargetId ||
                                 link.Kind != rule.Kind)
                            throw new InvalidDataException("Fragment conflicts with indexed target.");
                        rules[rule.SourceId] = rule;
                    }
                    if (families!=null)
                    {
                        foreach (var kind in families)
                        {
                            int expected = kind switch { "hero"=>160, "equipment"=>52, _=>50 };
                            if (seen.Count(id=>rules[id].Kind==kind)!=expected)
                                throw new InvalidDataException("Incomplete baseline recipe family.");
                        }
                    }
                }
            }
            // A routine baseline re-import must not silently disable reviewed recipes.
            using (var previous = Command(db,tx,"""
                SELECT source_id,kind,target_id,required,prototype_id,initial_level FROM fragment_rules
                LEFT JOIN fragment_equipment_levels USING(revision_id,source_id) WHERE required IS NOT NULL AND
                    revision_id=(SELECT revision_id FROM active_config WHERE feature='fragments')
                """))
            using (var reader = previous.ExecuteReader())
                while (reader.Read())
                {
                    int id=reader.GetInt32(0);
                    int? initial=reader.IsDBNull(5) ? null : reader.GetInt32(5);
                    if (initial!=null && rules.GetValueOrDefault(id) is {Required:not null,InitialLevel:null})
                        throw new InvalidDataException("Missing reviewed equipment level.");
                    if (rules.GetValueOrDefault(id)?.Required == null)
                    {
                        // Only an explicit family projection can retain other families.
                        // Revalidate their indexed targets against this same baseline.
                        if (families!=null && !families.Contains(reader.GetString(1)))
                        {
                            var kind=reader.GetString(1);
                            int target=reader.GetInt32(2);
                            if (kind=="item" ? !fragments.Contains(id) || !ContainsItem(normal,item,target)
                                : !rules.TryGetValue(id,out var link) || link.Kind!=kind || link.TargetId!=target)
                                throw new InvalidDataException("Previously reviewed product no longer matches baseline.");
                            rules[id]=new(id,kind,target,reader.GetInt32(3),reader.IsDBNull(4)?null:reader.GetInt32(4),initial);
                            continue;
                        }
                        if (verifiedRules != null) throw new InvalidDataException("Incomplete replacement recipe set.");
                        reader.Close();
                        Commit();
                        return;
                    }
                }
            var revision = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(rules.Values)));
            Execute(db, tx, "INSERT OR IGNORE INTO catalog_revisions VALUES($id,'1.4.4199','fragment-links')", ("$id",revision));
            foreach (var rule in rules.Values)
            {
                Execute(db, tx, "INSERT OR IGNORE INTO fragment_rules VALUES($r,$s,$k,$t,$n,$p)",
                    ("$r",revision), ("$s",rule.SourceId), ("$k",rule.Kind), ("$t",rule.TargetId),
                    ("$n",rule.Required), ("$p",rule.PrototypeId));
                if (rule.InitialLevel is int initial)
                    Execute(db,tx,"INSERT OR IGNORE INTO fragment_equipment_levels VALUES($r,$s,$l)",
                        ("$r",revision),("$s",rule.SourceId),("$l",initial));
            }
            Execute(db, tx, """
                INSERT INTO active_config VALUES('fragments',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id
                """, ("$r",revision));

            void ReadLinks(string sql, string kind, HashSet<int> valid)
            {
                using var query = Command(item, null, sql);
                using var rows = query.ExecuteReader();
                while (rows.Read())
                {
                    var source = rows.GetInt32(0);
                    if (!int.TryParse(rows.GetString(1), out var target) || !valid.Contains(target) ||
                        !rules.TryAdd(source, new(source,kind,target,null,null)))
                        throw new InvalidDataException("Unknown or duplicate fragment link.");
                }
            }
        }
        else if (verifiedRules != null) throw new InvalidDataException("Missing reference database directory.");
        Commit();
    }

    private static bool ContainsItem(SqliteConnection normal, SqliteConnection item, int template)
    {
        var table = ItemBagCatalog.TableFor(template) ?? throw new InvalidDataException();
        using var query = Command(table == "item_normal" ? normal : item, null,
            $"SELECT 1 FROM {table} WHERE id=$id", ("$id",template));
        return query.ExecuteScalar() != null;
    }

    private static HashSet<int> Ids(SqliteConnection db, string sql)
    {
        using var query = Command(db, null, sql);
        using var rows = query.ExecuteReader();
        var result = new HashSet<int>();
        while (rows.Read()) result.Add(rows.GetInt32(0));
        return result;
    }

    public (string? Revision, Dictionary<int,int> Types) Equipment()
    {
        using var db = catalog.Open();
        using var query = Command(db,null,"""
            SELECT revision_id,template_id,arm_type,equippable FROM equipment_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='equipment')
            UNION ALL
            SELECT revision_id,template_id,json_extract(definition_json,'$.equipType'),1 FROM content_templates
            WHERE kind='equipment' AND revision_id=(SELECT revision_id FROM active_config WHERE feature='content')
            """);
        using var rows = query.ExecuteReader();
        var types = new Dictionary<int,int>();
        string? key = null;
        while (rows.Read())
        {
            key ??= rows.GetString(0);
            if (rows.GetBoolean(3)) types.Add(rows.GetInt32(1),rows.GetInt32(2));
        }
        if (ContentRevision!=null && key!=null)
            key=Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key+"/"+ContentRevision)));
        return (key,types);
    }

    public FragmentCatalog Read()
    {
        using var db = catalog.Open();
        using var query = Command(db, null, """
            SELECT revision_id,source_id,kind,target_id,required,prototype_id,initial_level FROM fragment_rules
            LEFT JOIN fragment_equipment_levels USING(revision_id,source_id)
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='fragments')
            """);
        using var rows = query.ExecuteReader();
        string? revision = null;
        var rules = new Dictionary<int, FragmentRule>();
        while (rows.Read())
        {
            revision ??= rows.GetString(0);
            var source = rows.GetInt32(1);
            rules.Add(source, new(source,rows.GetString(2),rows.GetInt32(3),
                rows.IsDBNull(4) ? null : rows.GetInt32(4),rows.IsDBNull(5) ? null : rows.GetInt32(5),
                rows.IsDBNull(6) ? null : rows.GetInt32(6)));
        }
        return new(revision,rules);
    }
}
