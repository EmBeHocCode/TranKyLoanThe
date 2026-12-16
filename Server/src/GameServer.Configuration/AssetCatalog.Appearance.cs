using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    // CurrentConfigReader pairs entries by position. Neither parity nor the
    // hero prototype determines the picture index. Multiple pairs share quality.
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record AppearancePair(int MaleTemplateId, int FemaleTemplateId, int InitialQuality, int FashionId);

    private static Dictionary<int,DefaultAppearance> ExpandPairs(AppearancePair[]? pairs, string revision)
    {
        if (pairs is not {Length:>0}) throw new InvalidDataException("Empty protagonist appearance map.");
        var byQuality=new Dictionary<int,int>();
        var result=new Dictionary<int,DefaultAppearance>();
        foreach (var pair in pairs)
        {
            if (pair is null || pair.InitialQuality<=0 || pair.FashionId<=0 ||
                pair.MaleTemplateId<=0 || pair.FemaleTemplateId<=0 ||
                byQuality.GetValueOrDefault(pair.InitialQuality,pair.FashionId)!=pair.FashionId)
                throw new InvalidDataException("Invalid default fashion by initial quality.");
            byQuality[pair.InitialQuality]=pair.FashionId;
            Add(pair.MaleTemplateId,1);
            Add(pair.FemaleTemplateId,2);

            void Add(int templateId,int sex)
            {
                if (!result.TryAdd(templateId,new(templateId,pair.InitialQuality,sex,pair.FashionId,revision)))
                    throw new InvalidDataException("Duplicate protagonist template.");
            }
        }
        return result;
    }

    private static string AppearanceRevision(string json) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));

    private static void ImportDefaultFashion(SqliteConnection db, SqliteTransaction tx, string directory,
        SqliteConnection hero, JsonElement source)
    {
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web)
            { AllowDuplicateProperties=false, PropertyNameCaseInsensitive=false, NumberHandling=JsonNumberHandling.Strict };
        var pairs=source.Deserialize<AppearancePair[]>(options);
        var map=ExpandPairs(pairs,"");
        using var fashion=Reference(directory,"fashion.db");
        var outfits=Ids(fashion,"SELECT id FROM fashion WHERE id>0");
        var templates=Ids(hero,"SELECT id FROM hero WHERE id>0");
        if (map.Values.Any(x=>!templates.Contains(x.TemplateId) || !outfits.Contains(x.FashionId)))
            throw new InvalidDataException("Unknown protagonist or fashion template.");
        var previous=ReadDefaultAppearances(db,tx);
        if (previous.Any(x=>!map.TryGetValue(x.Key,out var next) || next.Sex!=x.Value.Sex))
            throw new InvalidDataException("Incomplete or incompatible protagonist replacement.");
        using (var starters=Command(db,tx,"SELECT template_id FROM starter_templates WHERE revision_id='offline-dev-06-starters'"))
        using (var rows=starters.ExecuteReader())
            while (rows.Read())
                if (!map.ContainsKey(rows.GetInt32(0))) throw new InvalidDataException("Missing starter appearance.");
        var json=JsonSerializer.Serialize(pairs!.OrderBy(p=>p.MaleTemplateId));
        var revision=AppearanceRevision(json);
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','protagonist-default-fashion');
            INSERT OR IGNORE INTO protagonist_appearance_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('default_fashion',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",json));
        _=ReadDefaultAppearances(db,tx);
    }

    private static Dictionary<int,DefaultAppearance> ReadDefaultAppearances(SqliteConnection db, SqliteTransaction? tx)
    {
        using var query=Command(db,tx,"""
            SELECT a.revision_id,p.rules_json FROM active_config a
            LEFT JOIN protagonist_appearance_rules p ON p.revision_id=a.revision_id
            WHERE a.feature='default_fashion'
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return [];
        var revision=row.GetString(0);
        if (row.IsDBNull(1) || AppearanceRevision(row.GetString(1))!=revision)
            throw new InvalidDataException("Missing or altered protagonist appearance policy.");
        return ExpandPairs(JsonSerializer.Deserialize<AppearancePair[]>(row.GetString(1)),revision);
    }

    public IReadOnlyDictionary<int,DefaultAppearance> DefaultAppearances()
    {
        using var db=catalog.Open();
        return ReadDefaultAppearances(db,null);
    }
}
