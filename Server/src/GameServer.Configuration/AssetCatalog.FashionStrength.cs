using System.Text.Json;
using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed record FashionStep(int ItemId,int Quantity,int Copper);
public sealed record FashionStrengthPolicy(string Revision,string WardrobeRevision,FashionStep[] Steps);

public sealed partial class AssetCatalog
{
    private sealed record StrengthInput(int[][] Steps,int[] Templates);

    private static FashionStrengthPolicy ParseStrength(string json,WardrobePolicy wardrobe)
    {
        var input=JsonSerializer.Deserialize<StrengthInput>(json,BookJson)
            ?? throw new InvalidDataException("Empty strength catalog.");
        if (input.Steps is not {Length:>0} || input.Steps.Length!=wardrobe.LevelFactor[2]-1 ||
            input.Steps.Any(s=>s is not [>0,>0,>0]) || input.Templates is not {Length:>0} ||
            !input.Templates.SequenceEqual(wardrobe.Outfits.Values.Where(o=>o.CanStrengthen)
                .Select(o=>o.Id).Order()) ||
            input.Templates.Any(id=>wardrobe.Outfits[id].BuiltIn || wardrobe.Outfits[id].Seconds!=0))
            throw new InvalidDataException("Invalid strength costs or eligibility.");
        return new(AppearanceRevision(json),wardrobe.Revision,
            input.Steps.Select(s=>new FashionStep(s[0],s[1],s[2])).ToArray());
    }

    private static void ImportStrength(SqliteConnection db,SqliteTransaction tx,SqliteConnection normal,JsonElement source)
    {
        var wardrobe=ReadWardrobe(db,tx) ?? throw new InvalidDataException("Missing wardrobe.");
        var json=JsonSerializer.Serialize(source.Deserialize<StrengthInput>(BookJson),BookJson);
        var policy=ParseStrength(json,wardrobe);
        var items=Ids(normal,"SELECT id FROM item_normal WHERE id>0");
        if (policy.Steps.Any(s=>!items.Contains(s.ItemId))) throw new InvalidDataException("Unknown fashion material.");
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','fashion_strength');
            INSERT OR IGNORE INTO fashion_strength_rules VALUES($r,$w,$json);
            INSERT INTO active_config VALUES('fashion_strength',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",policy.Revision),("$w",wardrobe.Revision),("$json",json));
        _=ReadStrength(db,tx);
    }

    private static FashionStrengthPolicy? ReadStrength(SqliteConnection db,SqliteTransaction tx)
    {
        using var cmd=Command(db,tx,"""
            SELECT a.revision_id,s.wardrobe_revision,s.rules_json FROM active_config a
            LEFT JOIN fashion_strength_rules s ON s.revision_id=a.revision_id WHERE a.feature='fashion_strength'
            """);
        using var row=cmd.ExecuteReader();
        if (!row.Read()) return null;
        if (row.IsDBNull(2)) throw new InvalidDataException("Missing strength catalog.");
        var (revision,parent,json)=(row.GetString(0),row.GetString(1),row.GetString(2));
        row.Close();
        var wardrobe=ReadWardrobe(db,tx);
        if (wardrobe==null || parent!=wardrobe.Revision || revision!=AppearanceRevision(json))
            throw new InvalidDataException("Stale or altered strength catalog.");
        return ParseStrength(json,wardrobe);
    }

    public FashionStrengthPolicy? FashionStrength()
    {
        using var db=catalog.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var policy=ReadStrength(db,tx);
        tx.Commit();
        return policy;
    }
}
