using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    private static void ImportEvolution(SqliteConnection db, SqliteTransaction tx, string directory,
        JsonElement source, SqliteConnection normal, SqliteConnection item, HashSet<int> heroes)
    {
        using var progress=Reference(directory,"hero_progress.db");
        var ids=Ids(progress,"SELECT id FROM hero_progress WHERE id>0");
        var rows=source.Deserialize<EvolutionRule[]>(JsonSerializerOptions.Web);
        if (rows is not {Length:>0}) throw new InvalidDataException("Missing evolution rules.");
        var keys=new HashSet<(int,int)>();
        bool ValidItem(EvolutionCost? cost) => cost is {Count:>0} &&
            ItemBagCatalog.TableFor(cost.TemplateId)!=null && ContainsItem(normal,item,cost.TemplateId);
        foreach (var row in rows)
        {
            if (row is null || !heroes.Contains(row.TemplateId) || !ids.Contains(row.RuleId) ||
                row.Step<1 || !keys.Add((row.TemplateId,row.Step)) || row.RequiredLevel<1 ||
                row.Copper is not >=0 || row.PrototypeId<=0 || row.MainOnly==null || row.AdvancedGate==null ||
                !ValidItem(row.Item) || (row.Extra!=null && (!ValidItem(row.Extra) ||
                    row.Extra.TemplateId==row.Item.TemplateId)) ||
                (row.Hero!=null && (!heroes.Contains(row.Hero.TemplateId) || row.Hero.Count<=0)) ||
                (row.NewTemplateId is int target ? !heroes.Contains(target) || row.NewPrototypeId!=row.PrototypeId :
                    row.NewPrototypeId!=null))
                throw new InvalidDataException("Invalid evolution projection.");
        }
        // Refuse partial replacement of a reviewed template/step pair.
        using var old=Command(db,tx,"""
            SELECT rules_json FROM evolution_rules WHERE revision_id=(
                SELECT revision_id FROM active_config WHERE feature='evolution')
            """);
        if (old.ExecuteScalar() is string prior &&
            JsonSerializer.Deserialize<EvolutionRule[]>(prior)!.Any(r=>!keys.Contains((r.TemplateId,r.Step))))
            throw new InvalidDataException("Incomplete evolution replacement.");
        var json=JsonSerializer.SerializeToUtf8Bytes(rows.OrderBy(r=>r.TemplateId).ThenBy(r=>r.Step));
        var revision=Convert.ToHexStringLower(SHA256.HashData(json));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','hero-progress');
            INSERT OR IGNORE INTO evolution_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('evolution',$r) ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$json",System.Text.Encoding.UTF8.GetString(json)));
    }

    public EvolutionPolicy? Evolution()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM evolution_rules
            WHERE revision_id=(SELECT revision_id FROM active_config WHERE feature='evolution')
            """);
        using var row=query.ExecuteReader();
        return row.Read() ? new(row.GetString(0),JsonSerializer.Deserialize<EvolutionRule[]>(row.GetString(1))!
            .ToDictionary(r=>(r.TemplateId,r.Step))) : null;
    }
}
