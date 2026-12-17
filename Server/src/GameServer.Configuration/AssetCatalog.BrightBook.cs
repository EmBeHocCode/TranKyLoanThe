using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed record BookCell(int[][] Affixes,int AttrId,int BookId,int Id,int[] Links,int Quality);
public sealed record BookOutfit(int Id,int Quality);
public sealed record BookGift(int[][] Affixes,int Id,int Lines);
public sealed record BookSkill(int[][] Anger,int[][] Attack,int Id,int Lines);
public sealed record BookPage(BookGift[] Gifts,int Id,int MinimumQuality,int RequiredGifts,BookSkill[] Special);
public sealed record BrightBookPolicy(string Revision,string WardrobeRevision,
    IReadOnlyDictionary<int,BookCell> Cells,IReadOnlyDictionary<int,int> Qualities,BookPage[] Pages);

public sealed partial class AssetCatalog
{
    // Canonical property order matches content.canonical. Arrays retain the reader's order.
    private sealed record BookInput(BookCell[] Cells,BookOutfit[] Outfits,BookPage[] Pages);
    private static readonly JsonSerializerOptions BookJson=new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties=false,PropertyNameCaseInsensitive=false,
        NumberHandling=JsonNumberHandling.Strict,RespectRequiredConstructorParameters=true,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
    };

    private static BrightBookPolicy ValidateBook(BookInput input,WardrobePolicy wardrobe,string revision)
    {
        static bool Pairs(int[][]? rows) => rows!=null && rows.All(pair=>pair is [>0,>0]);
        if (input.Pages is not {Length:>0} || input.Cells is not {Length:>0} || input.Outfits is not {Length:>0})
            throw new InvalidDataException("Missing Bright Book rules.");
        var qualities=new Dictionary<int,int>();
        foreach (var outfit in input.Outfits)
            if (outfit is not {Quality:>0} || !wardrobe.Outfits.ContainsKey(outfit.Id) ||
                !qualities.TryAdd(outfit.Id,outfit.Quality))
                throw new InvalidDataException("Invalid Bright Book outfit.");
        if (qualities.Count!=wardrobe.Outfits.Count)
            throw new InvalidDataException("Missing outfit quality.");
        var cells=new Dictionary<int,BookCell>();
        var affixes=new HashSet<int>();
        foreach (var cell in input.Cells)
            if (cell is not {Id:>0,AttrId:>0,BookId:>0,Affixes.Length:>0} || cell.BookId>input.Pages.Length ||
                !Pairs(cell.Affixes) || !affixes.Add(cell.AttrId) || !cells.TryAdd(cell.Id,cell) ||
                !(cell.Links is [] && cell.Quality>0 || cell.Links is [var a,var b] && a!=b && cell.Quality==0))
                throw new InvalidDataException("Invalid or duplicate Bright Book cell.");
        foreach (var cell in cells.Values)
            foreach (int link in cell.Links)
                if (!cells.TryGetValue(link,out var slot) || slot.BookId!=cell.BookId || slot.Links.Length!=0)
                    throw new InvalidDataException("Bright Book line must connect two slots on its page.");

        int maximum=0;
        for (int i=0;i<input.Pages.Length;i++)
        {
            var page=input.Pages[i];
            var rows=cells.Values.Where(c=>c.BookId==i+1).ToArray();
            int lines=rows.Count(c=>c.Links.Length==2);
            if (page is not {MinimumQuality:>0,RequiredGifts:>=0,Gifts.Length:>0,Special.Length:0 or 2} ||
                page.Id!=i+1 || page.RequiredGifts>maximum || rows.Any(c=>c.Links.Length==0 && c.Quality<page.MinimumQuality) ||
                page.Gifts.Any(g=>g is not {Id:>0,Lines:>0} || g.Lines>lines || !Pairs(g.Affixes)) ||
                page.Special.Any(s=>s is not {Id:>0,Lines:>0,Anger.Length:>0,Attack.Length:>0} ||
                    s.Lines>lines || !Pairs(s.Anger) || !Pairs(s.Attack)) ||
                page.Gifts.DistinctBy(g=>g.Id).Count()!=page.Gifts.Length ||
                page.Special.DistinctBy(s=>s.Id).Count()!=page.Special.Length)
                throw new InvalidDataException("Invalid Bright Book page or talent.");
            maximum+=page.Gifts.Length+(page.Special.Length>0 ? 1 : 0);
        }
        return new(revision,wardrobe.Revision,cells,qualities,input.Pages);
    }

    private static void ImportBrightBook(SqliteConnection db,SqliteTransaction tx,string directory,JsonElement source)
    {
        var input=source.Deserialize<BookInput>(BookJson) ?? throw new InvalidDataException("Empty Bright Book.");
        var json=JsonSerializer.Serialize(input,BookJson);
        var wardrobe=ReadWardrobe(db,tx) ?? throw new InvalidDataException("Missing wardrobe.");
        var policy=ValidateBook(input,wardrobe,AppearanceRevision(json));
        using var book=Reference(directory,"brightBook.db");
        using var gift=Reference(directory,"herogift.db");
        if (!Ids(book,"SELECT id FROM bright_book_tab WHERE id>0").SetEquals(input.Pages.Select(p=>p.Id)) ||
            !Ids(book,"SELECT id FROM bright_book_gift WHERE id>0").SetEquals(input.Pages.SelectMany(p=>p.Special).Select(g=>g.Id)) ||
            !Ids(book,"SELECT id FROM bright_book_attr WHERE id>0").IsSupersetOf(input.Cells.Select(c=>c.AttrId)) ||
            !Ids(gift,"SELECT id FROM herogift WHERE id>0").IsSupersetOf(input.Pages.SelectMany(p=>p.Gifts).Select(g=>g.Id)))
            throw new InvalidDataException("Bright Book reference index mismatch.");
        using var cmd=book.CreateCommand();
        cmd.CommandText="SELECT id,CAST(book_id AS INTEGER) FROM bright_book_map WHERE id>0";
        using var rows=cmd.ExecuteReader();
        var missing=policy.Cells.Keys.ToHashSet();
        while (rows.Read())
        {
            int id=rows.GetInt32(0);
            if (!missing.Remove(id) || policy.Cells[id].BookId!=rows.GetInt32(1))
                throw new InvalidDataException("Bright Book map owner mismatch.");
        }
        if (missing.Count!=0) throw new InvalidDataException("Unknown Bright Book cells.");
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','bright_book');
            INSERT OR IGNORE INTO bright_book_rules VALUES($r,$w,$json);
            INSERT INTO active_config VALUES('bright_book',$r)
                ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",policy.Revision),("$w",wardrobe.Revision),("$json",json));
        _=ReadBrightBook(db,tx);
    }

    private static BrightBookPolicy? ReadBrightBook(SqliteConnection db,SqliteTransaction tx)
    {
        using var cmd=Command(db,tx,"""
            SELECT a.revision_id,b.wardrobe_revision,b.rules_json FROM active_config a
            LEFT JOIN bright_book_rules b ON b.revision_id=a.revision_id WHERE a.feature='bright_book'
            """);
        using var row=cmd.ExecuteReader();
        if (!row.Read()) return null;
        if (row.IsDBNull(2) || AppearanceRevision(row.GetString(2))!=row.GetString(0))
            throw new InvalidDataException("Missing or altered Bright Book.");
        var (revision,required,json)=(row.GetString(0),row.GetString(1),row.GetString(2));
        row.Close();
        var wardrobe=ReadWardrobe(db,tx);
        if (wardrobe==null || wardrobe.Revision!=required)
            throw new InvalidDataException("Stale Bright Book wardrobe.");
        var input=JsonSerializer.Deserialize<BookInput>(json,BookJson) ?? throw new InvalidDataException("Empty Bright Book.");
        return ValidateBook(input,wardrobe,revision);
    }

    public BrightBookPolicy? BrightBook()
    {
        using var db=catalog.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var policy=ReadBrightBook(db,tx);
        tx.Commit();
        return policy;
    }
}
