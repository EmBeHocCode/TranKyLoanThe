using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OutfitRule(int Id,bool BuiltIn,int Seconds,bool CanStrengthen);
public sealed record WardrobePolicy(string Revision,string DefaultRevision,int[] LevelFactor,
    IReadOnlyDictionary<int,OutfitRule> Outfits)
{
    public int StrengthLimit(int playerLevel) => checked((int)Math.Min(
        Math.Floor(LevelFactor[0]/10000d*playerLevel+LevelFactor[1]),LevelFactor[2]));
}

public sealed partial class AssetCatalog
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record WardrobeInput(AppearancePair[] Defaults,int[] LevelFactor,OutfitRule[] Outfits);

    private static WardrobePolicy ParseWardrobe(SqliteConnection db,SqliteTransaction? tx,string json)
    {
        var input=JsonSerializer.Deserialize<WardrobeInput>(json)
            ?? throw new InvalidDataException("Empty wardrobe policy.");
        var defaults=ReadDefaultAppearances(db,tx);
        var expected=ExpandPairs(input.Defaults,"");
        if (expected.Count!=defaults.Count || defaults.Any(p=>!expected.TryGetValue(p.Key,out var other)
            || other!=p.Value with {Revision=""}))
            throw new InvalidDataException("Wardrobe does not match protagonist rules.");
        var builtIn=defaults.Values.Select(x=>x.FashionId).ToHashSet();
        var rows=new Dictionary<int,OutfitRule>();
        if (input.LevelFactor is not [>0,_,>0] || input.Outfits is not {Length:>0})
            throw new InvalidDataException("Missing wardrobe limits.");
        foreach (var row in input.Outfits)
            if (row is null || row.Id<=0 || row.Seconds<0 || row.BuiltIn!=builtIn.Contains(row.Id)
                || row.BuiltIn && (row.Seconds!=0 || row.CanStrengthen) || !rows.TryAdd(row.Id,row))
                throw new InvalidDataException("Invalid or repeated wardrobe template.");
        var result=new WardrobePolicy(AppearanceRevision(json),defaults.Values.First().Revision,input.LevelFactor,rows);
        if (!builtIn.IsSubsetOf(rows.Keys) || result.StrengthLimit(1)<1)
            throw new InvalidDataException("Incomplete wardrobe rules.");
        return result;
    }

    private static void ImportWardrobe(SqliteConnection db,SqliteTransaction tx,string directory,JsonElement source)
    {
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {AllowDuplicateProperties=false,PropertyNameCaseInsensitive=false,NumberHandling=JsonNumberHandling.Strict};
        var input=source.Deserialize<WardrobeInput>(options);
        if (input?.Defaults is null || input.Outfits is null)
            throw new InvalidDataException("Incomplete wardrobe input.");
        var json=JsonSerializer.Serialize(input with {
            Defaults=input.Defaults.OrderBy(x=>x.MaleTemplateId).ToArray(),
            Outfits=input.Outfits.OrderBy(x=>x.Id).ToArray()});
        var policy=ParseWardrobe(db,tx,json);
        using var fashion=Reference(directory,"fashion.db");
        if (!Ids(fashion,"SELECT id FROM fashion WHERE id>0").SetEquals(policy.Outfits.Keys))
            throw new InvalidDataException("Wardrobe does not cover the baseline fashion index.");
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','wardrobe');
            INSERT OR IGNORE INTO wardrobe_rules VALUES($r,$json);
            INSERT INTO active_config VALUES('wardrobe',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",policy.Revision),("$json",json));
        _=ReadWardrobe(db,tx);
    }

    private static WardrobePolicy? ReadWardrobe(SqliteConnection db,SqliteTransaction? tx)
    {
        using var cmd=Command(db,tx,"""
            SELECT a.revision_id,w.rules_json FROM active_config a
            LEFT JOIN wardrobe_rules w ON w.revision_id=a.revision_id WHERE a.feature='wardrobe'
            """);
        using var row=cmd.ExecuteReader();
        if (!row.Read()) return null;
        if (row.IsDBNull(1) || AppearanceRevision(row.GetString(1))!=row.GetString(0))
            throw new InvalidDataException("Missing or altered wardrobe rules.");
        var json=row.GetString(1);
        row.Close();
        return ParseWardrobe(db,tx,json);
    }

    public WardrobePolicy? Wardrobe()
    {
        using var db=catalog.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var policy=ReadWardrobe(db,tx);
        tx.Commit();
        return policy;
    }
}
