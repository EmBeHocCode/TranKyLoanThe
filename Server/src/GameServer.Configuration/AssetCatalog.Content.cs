using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    private sealed record ContentPack(string Version,string Origin,Template[] Templates);
    private sealed record Template(string Kind,int TemplateId,string Key,string Path,string Name,
        int Quality,int Width,int Height,string Sha256,int? BagType,int? EquipType,int? PrototypeId,JsonElement? Display,
        string? MotionKey,string? MotionSha256,JsonElement? ModelDisplay);
    private static readonly JsonSerializerOptions ContentJson = new(JsonSerializerDefaults.Web) {
        PropertyNameCaseInsensitive=false, NumberHandling=JsonNumberHandling.Strict,
        AllowDuplicateProperties=false, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
    };
    public string? ContentRevision { get; private set; }

    private static void ValidateDisplay(Template template,bool model=false)
    {
        if ((model ? template.ModelDisplay : template.Display) is not JsonElement display) return;
        if (model && template.MotionKey==null)
            throw new InvalidDataException("Model display requires a motion.");
        if (display.ValueKind!=JsonValueKind.Object)
            throw new InvalidDataException("Invalid display rules.");
        foreach (var view in display.EnumerateObject())
        {
            var known=model ? view.Name is "lobby" or "formation" or "detail"
                : view.Name is "bag" or "roster" or "equipment" or "formation" or "battle" or "lobby" or "reward";
            if (!known || view.Value.ValueKind!=JsonValueKind.Object)
                throw new InvalidDataException("Invalid display context.");
            foreach (var property in view.Value.EnumerateObject())
            {
                var value=property.Value;
                if (model && property.Name=="crop")
                    throw new InvalidDataException("Cannot crop an armature.");
                if (property.Name=="aspect")
                {
                    if (value.ValueKind!=JsonValueKind.String || value.GetString() is not ("fit" or "fill" or "stretch"))
                        throw new InvalidDataException("Invalid aspect mode.");
                    continue;
                }
                var (count,low,high)=property.Name switch {
                    "scale" => (1,0.001,100), "offset" => (2,-8192d,8192),
                    "anchor" => (2,0d,1), "size" => (2,1d,8192), "crop" => (4,0d,4096),
                    _ => throw new InvalidDataException("Unknown display transform.")
                };
                if (count>1 && (value.ValueKind!=JsonValueKind.Array || value.GetArrayLength()!=count))
                    throw new InvalidDataException("Invalid display vector.");
                var numbers=new double[count];
                for (int i=0;i<count;i++)
                {
                    var component=count==1 ? value : value[i];
                    if (component.ValueKind!=JsonValueKind.Number || !component.TryGetDouble(out numbers[i])
                        || !double.IsFinite(numbers[i]) || numbers[i]<low || numbers[i]>high)
                        throw new InvalidDataException("Invalid display value.");
                }
                if (property.Name=="crop" && (numbers[2]<=0 || numbers[3]<=0 ||
                    numbers[0]+numbers[2]>template.Width || numbers[1]+numbers[3]>template.Height))
                    throw new InvalidDataException("Crop outside texture.");
            }
        }
    }

    private static Template[] LoadContent(SqliteConnection db,SqliteTransaction tx,string? path,
        bool testing,out string? revision)
    {
        using var prior=Command(db,tx,"""
            SELECT revision_id,source_kind FROM active_config JOIN catalog_revisions ON id=revision_id
            WHERE feature='content'
            """);
        using var rows=prior.ExecuteReader();
        revision=null;
        if (rows.Read())
        {
            revision=rows.GetString(0);
            if (!testing && rows.GetString(1)=="content-fixture")
                throw new InvalidDataException("Fixture catalog requires Testing.");
        }
        rows.Close();
        using var old=Command(db,tx,"SELECT definition_json FROM content_templates WHERE revision_id=$key",
            ("$key",revision??""));
        using var records=old.ExecuteReader();
        var previous=new Dictionary<(string,int),Template>();
        while (records.Read())
        {
            var entry=JsonSerializer.Deserialize<Template>(records.GetString(0),ContentJson)!;
            previous.Add((entry.Kind,entry.TemplateId),entry);
        }
        records.Close();
        if (path==null) return previous.Values.ToArray();
        var bytes=File.ReadAllBytes(path);
        var pack=JsonSerializer.Deserialize<ContentPack>(bytes,ContentJson);
        if (pack is not { Version:"1.4.4199", Templates.Length:>0 and <=10000 } ||
            !(pack.Origin=="authored" || testing && pack.Origin=="fixture"))
            throw new InvalidDataException("Content origin or version unavailable in this environment.");
        revision=Convert.ToHexStringLower(SHA256.HashData(bytes));
        Execute(db,tx,"INSERT OR IGNORE INTO catalog_revisions VALUES($key,'1.4.4199',$origin)",
            ("$key",revision),("$origin","content-"+pack.Origin));
        var keys=new HashSet<string>();
        var ids=new HashSet<(string,int)>();
        foreach (var t in pack.Templates)
        {
            if (t==null || string.IsNullOrEmpty(t.Key) || !ids.Add((t.Kind,t.TemplateId)) || !keys.Add(t.Key) ||
                !Regex.IsMatch(t.Key,@"\A[a-z][a-z0-9_.-]{0,95}\z") ||
                !Regex.IsMatch(t.Sha256??"",@"\A[0-9a-f]{64}\z") ||
                string.IsNullOrWhiteSpace(t.Name) || t.Name.Length>160 || t.Name.Any(char.IsControl) ||
                t.Quality is <1 or >6 || t.Width is <1 or >4096 || t.Height is <1 or >4096)
                throw new InvalidDataException("Invalid template or resource.");
            var folder=t switch {
                {Kind:"hero",TemplateId:>0,PrototypeId:>0,EquipType:null,BagType:null}=>"hero",
                {Kind:"equipment",TemplateId:>100000 and <=180000,EquipType:>=1 and <=4,PrototypeId:null,BagType:null}=>"(?:ArmSmall|EquipSmall)",
                {Kind:"item",TemplateId:>10000 and <=20000,BagType:>=1 and <=6,PrototypeId:null,EquipType:null}=>"item",
                _=>throw new InvalidDataException("Invalid template type or routing.")
            };
            if (!Regex.IsMatch(t.Path??"",@"\AgameImage/icon/"+folder+@"/[A-Za-z0-9_-]+\.png\z"))
                throw new InvalidDataException("Unexpected asset path.");
            if ((t.MotionKey!=null || t.MotionSha256!=null) &&
                (t.Kind!="hero" || !Regex.IsMatch(t.MotionKey??"", @"\A[A-Za-z0-9_-]{1,96}\z") ||
                 !Regex.IsMatch(t.MotionSha256??"", @"\A[0-9a-f]{64}\z")))
                throw new InvalidDataException("Invalid hero motion binding.");
            ValidateDisplay(t);
            ValidateDisplay(t,model:true);
            if (previous.Remove((t.Kind,t.TemplateId),out var oldRow) &&
                (oldRow.EquipType!=t.EquipType || oldRow.PrototypeId!=t.PrototypeId || oldRow.Key!=t.Key))
                throw new InvalidDataException("Cannot reinterpret an existing template.");
            Execute(db,tx,"INSERT OR IGNORE INTO content_templates VALUES($r,$kind,$id,$key,$json)",
                ("$r",revision),("$kind",t.Kind),("$id",t.TemplateId),("$key",t.Key),
                ("$json",JsonSerializer.Serialize(t,ContentJson)));
        }
        if (previous.Count!=0) throw new InvalidDataException("Content update removed existing templates.");
        Execute(db,tx,"""
            INSERT INTO active_config VALUES('content',$r)
            ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id
            """,("$r",revision));
        return pack.Templates;
    }
}
