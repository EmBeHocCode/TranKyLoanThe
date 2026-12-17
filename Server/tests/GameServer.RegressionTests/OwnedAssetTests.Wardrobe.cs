using System.Security.Cryptography;
using System.Text;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    // Synthetic rules and internal reward origins only, never a player seed or an HTTP grant.
    [Fact]
    public void WardrobeIsOwnerBoundAndExpirationDoesNotRestoreAnOldChoice()
    {
        File.WriteAllText(path+".gate.json",
            """{"version":"1.4.4199","function_node":[{"id":67,"require_lv":2},{"id":186,"require_lv":3}]}""");
        new ConfigCatalog(path+".catalog.sqlite3").Initialize(path+".gate.json");
        var config=new ConfigCatalog(path+".catalog.sqlite3");
        var store=new SqliteDatabase(path+".catalog.sqlite3");
        const string pair="""[{"MaleTemplateId":1,"FemaleTemplateId":2,"InitialQuality":2,"FashionId":7}]""";
        const string policy="""{"Defaults":[{"MaleTemplateId":1,"FemaleTemplateId":2,"InitialQuality":2,"FashionId":7}],"LevelFactor":[20000,0,300],"Outfits":[{"Id":7,"BuiltIn":true,"Seconds":0,"CanStrengthen":false},{"Id":8,"BuiltIn":false,"Seconds":20,"CanStrengthen":false},{"Id":9,"BuiltIn":false,"Seconds":0,"CanStrengthen":true},{"Id":10,"BuiltIn":false,"Seconds":0,"CanStrengthen":true}]}""";
        static string Hash(string json)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        const string book="""{"cells":[{"affixes":[[11,1000],[11,200]],"attrId":101,"bookId":1,"id":1004,"links":[],"quality":5},{"affixes":[[1,3]],"attrId":102,"bookId":1,"id":1005,"links":[],"quality":6},{"affixes":[[11,50]],"attrId":104,"bookId":1,"id":1006,"links":[],"quality":5},{"affixes":[[111,10]],"attrId":103,"bookId":1,"id":1010,"links":[1004,1005],"quality":0}],"outfits":[{"id":7,"quality":5},{"id":8,"quality":6},{"id":9,"quality":5},{"id":10,"quality":5}],"pages":[{"gifts":[{"affixes":[[174,1000]],"id":11,"lines":1}],"id":1,"minimumQuality":5,"requiredGifts":0,"special":[]}]}""";
        var rev=Hash(policy);
        var prices=System.Text.Json.JsonSerializer.Serialize(new {
            steps=Enumerable.Range(1,299).Select(i=>new[]{10015,2,5*i}),templates=new[]{9,10}});
        using (var db=store.Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO catalog_revisions VALUES($p,'synthetic','pair'),($r,'synthetic','wardrobe');
                INSERT INTO protagonist_appearance_rules VALUES($p,$pair);
                INSERT INTO wardrobe_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('default_fashion',$p),('wardrobe',$r);
                INSERT INTO catalog_revisions VALUES($b,'synthetic','bright_book');
                INSERT INTO bright_book_rules VALUES($b,$r,$book);
                INSERT INTO active_config VALUES('bright_book',$b);
                INSERT INTO catalog_revisions VALUES($s,'synthetic','fashion_strength');
                INSERT INTO fashion_strength_rules VALUES($s,$r,$prices);
                INSERT INTO active_config VALUES('fashion_strength',$s);
                """,("$p",Hash(pair)),("$r",rev),("$pair",pair),("$rules",policy),("$b",Hash(book)),("$book",book),("$s",Hash(prices)),("$prices",prices));
            tx.Commit();
        }
        var clock=new GameClock(10000);
        var repo=new SqliteCharacterRepository(database,clock);
        Wardrobe Start()=>new(new SqliteCharacterRepository(database,clock),new AssetCatalog(store),config,clock);
        var wardrobe=Start();
        LocalProfile Read()=>wardrobe.ForClient(repo.Read(account)!);
        ChangeFashion Choose(int outfit)=>new(outfit,"visual",Read().Revision,rev);
        Assert.Null(Read().Wardrobe);
        Reject("level_locked",()=>wardrobe.Select(account,Choose(7)));
        Change("UPDATE characters SET level=2 WHERE id=$id");
        var empty=Read().Wardrobe!;
        Assert.Empty(empty.Owned);
        Assert.Equal(7,empty.VisualId);
        Assert.Equal(7,empty.AttributeId);
        Assert.Equal(4,empty.StrengthLimit);
        Assert.Null(empty.BrightBook);
        Change("UPDATE characters SET level=3 WHERE id=$id");
        Assert.Empty(Read().Wardrobe!.BrightBook!);
        Assert.Equal(Hash(book),Read().Wardrobe!.BrightBookEffects!.Revision);
        Assert.Empty(Read().Wardrobe!.BrightBookEffects!.Affixes);
        var settlement=new RewardSettlement(new SqliteRewardRepository(database,clock),catalog);
        bool Grant(string source,params int[] ids)=>settlement.Grant(id,new("test",source,"once"),
            new([new("gold",1)],[],FashionIds:ids));
        Reject("invalid_fashion_reward",()=>Grant("builtin",7));
        Reject("invalid_fashion_reward",()=>Grant("foreign",100));
        Assert.True(Grant("first",8,9));
        Assert.False(Grant("first",9,8));
        Reject("reward_payload_conflict",()=>Grant("first",9));
        Reject("fashion_already_owned",()=>Grant("duplicate",8));
        Assert.Equal(1,Read().Gold);
        Change("UPDATE characters SET level=2 WHERE id<>$id");
        var second=wardrobe.ForClient(repo.Read(other)!);
        Assert.Empty(second.Wardrobe!.Owned);
        Reject("fashion_unavailable",()=>wardrobe.Select(other,new(8,"visual",second.Revision,rev)));
        Assert.Equal(second.Revision,repo.Read(other)!.Revision);
        ChangeBookSlot Put(int target,int outfit=0,int source=0)=>new(1,target,outfit,source,Read().Revision,Hash(book));
        LocalProfile Apply(ChangeBookSlot request)=>wardrobe.ChangeBook(account,request);
        var first=Put(1004,9);
        Reject("level_locked",()=>wardrobe.ChangeBook(other,first with {Revision=second.Revision}));
        Change("UPDATE characters SET level=3 WHERE id<>$id");
        Reject("fashion_unavailable",()=>wardrobe.ChangeBook(other,first with {Revision=second.Revision}));
        Reject("invalid_book_change",()=>Apply(first with {SourceSlotId=1006}));
        Reject("invalid_book_slot",()=>Apply(first with {BookId=2}));
        Reject("invalid_book_slot",()=>Apply(Put(1010,9)));
        Reject("stale_bright_book",()=>Apply(first with {CatalogRevision=rev}));
        Reject("book_slot_empty",()=>Apply(Put(1004)));
        Reject("book_quality_mismatch",()=>Apply(Put(1005,9)));
        Reject("fashion_unavailable",()=>Apply(Put(1005,8)));
        Reject("fashion_unavailable",()=>Apply(Put(1004,7)));
        Change("UPDATE wardrobe_grants SET equipped_attribute=1 WHERE character_id=$id AND fashion_id=9");
        Reject("fashion_unavailable",()=>Apply(first));
        Change("UPDATE wardrobe_grants SET equipped_attribute=0 WHERE character_id=$id");
        Assert.Equal(first.Revision+1,Apply(first).Revision);
        Assert.Equal(first.Revision+1,Apply(first).Revision);
        Reject("stale_profile",()=>Apply(first with {FashionId=0}));
        Reject("fashion_already_placed",()=>Apply(Put(1006,9)));
        Reject("book_quality_mismatch",()=>Apply(Put(1005,0,1004)));
        var move=Put(1006,0,1004);
        Assert.Equal(50,Apply(move).Wardrobe!.BrightBookEffects!.Affixes[11]);
        Assert.Equal(move.Revision+1,Apply(move).Revision);
        Reject("stale_profile",()=>Apply(first));
        var takeOff=Put(1006);
        Assert.Empty(Apply(takeOff).Wardrobe!.BrightBookEffects!.Affixes);
        Assert.Empty(Apply(takeOff).Wardrobe!.BrightBook!);
        Apply(Put(1004,9));
        Assert.Equal(1200,Read().Wardrobe!.BrightBookEffects!.Affixes[11]);
        Change("UPDATE bright_book_slots SET book_id=2 WHERE character_id=$id");
        Assert.Null(Read().Wardrobe!.BrightBook);
        Change("UPDATE bright_book_slots SET book_id=1,slot_id=1005 WHERE character_id=$id");
        Assert.Null(Read().Wardrobe!.BrightBookEffects);
        Change("UPDATE bright_book_slots SET slot_id=1004 WHERE character_id=$id");
        var placement=new BrightBookSlot(1,1004,9);
        Assert.Equal(placement,Assert.Single(Read().Wardrobe!.BrightBook!));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>
            Change("INSERT INTO bright_book_slots VALUES($id,2,1016,9,'test','first','once')"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>
            Change("INSERT INTO bright_book_slots SELECT id,1,1004,9,'test','first','once' FROM characters WHERE id<>$id"));
        Change("UPDATE characters SET level=3 WHERE id<>$id");
        Assert.Empty(wardrobe.ForClient(repo.Read(other)!).Wardrobe!.BrightBook!);
        Change("UPDATE wardrobe_grants SET equipped_attribute=1 WHERE character_id=$id AND fashion_id=9");
        Assert.Null(Read().Wardrobe!.BrightBook);
        Change("UPDATE wardrobe_grants SET equipped_attribute=0 WHERE character_id=$id");
        var json=System.Text.Json.JsonSerializer.Serialize(Read().Wardrobe);
        Assert.DoesNotContain("Placement",json);
        Assert.DoesNotContain("GrantRevision",json);
        Assert.DoesNotContain("AcquiredAt",json);
        var before=Read().Revision;
        Change("UPDATE wardrobe_grants SET expires_at=expires_at+1 WHERE character_id=$id AND fashion_id=8");
        Assert.Null(Read().Wardrobe);
        Reject("wardrobe_unavailable",()=>wardrobe.Select(account,Choose(9)));
        Assert.Equal(before,Read().Revision);
        Change("UPDATE wardrobe_grants SET expires_at=expires_at-1 WHERE character_id=$id AND fashion_id=8");
        Assert.Equal(2,Read().Wardrobe!.Owned.Count);
        Reject("stale_wardrobe",()=>wardrobe.Select(account,Choose(8) with {CatalogRevision=Revision}));
        Reject("fashion_attributes_unavailable",()=>wardrobe.Select(account,Choose(9) with {Slot="attribute"}));
        Reject("invalid_fashion_selection",()=>wardrobe.Select(account,Choose(9) with {Slot="both"}));
        var wear=Choose(8);
        var worn=wardrobe.Select(account,wear);
        Assert.Equal(8,worn.Wardrobe!.VisualId);
        Assert.Equal(7,worn.Wardrobe.AttributeId);
        Assert.Equal(wear.Revision+1,worn.Revision);
        Assert.Equal(worn.Revision,wardrobe.Select(account,wear).Revision);
        Reject("stale_profile",()=>wardrobe.Select(account,wear with {FashionId=9}));
        CharacterMigration.Apply(database);
        wardrobe=Start();
        Assert.Equal(placement,Assert.Single(Read().Wardrobe!.BrightBook!));
        clock.Now+=20;
        Assert.Equal(8,Read().Wardrobe!.VisualId);
        Assert.Equal(10020,Read().Wardrobe!.Owned.Single(x=>x.FashionId==8).ExpiresAt);
        clock.Now++;
        Assert.Equal(7,Read().Wardrobe!.VisualId);
        Assert.Equal(9,Assert.Single(Read().Wardrobe!.Owned).FashionId);
        Reject("fashion_unavailable",()=>wardrobe.Select(account,Choose(8)));
        Assert.False(Grant("first",8,9));
        Assert.True(Grant("second",8));
        Assert.Equal(7,Read().Wardrobe!.VisualId);
        Assert.Equal(10041,Read().Wardrobe!.Owned.Single(x=>x.FashionId==8).ExpiresAt);
        Assert.Equal(9,wardrobe.Select(account,Choose(9)).Wardrobe!.VisualId);
        Assert.Equal(7,wardrobe.Select(account,Choose(7)).Wardrobe!.VisualId);
        Assert.Equal(2,Read().Gold);
        Assert.True(Grant("swap",10));
        Apply(Put(1006,10));
        var swap=Put(1004,0,1006);
        Assert.Equal(new[]{10,9},Apply(swap).Wardrobe!.BrightBook!.Select(p=>p.FashionId));
        wardrobe=Start();
        Assert.Equal(new[]{10,9},Apply(swap).Wardrobe!.BrightBook!.Select(p=>p.FashionId));
        Apply(Put(1006));
        Assert.Equal(9,Assert.Single(Apply(Put(1004,9)).Wardrobe!.BrightBook!).FashionId);
        Assert.Contains(Read().Wardrobe!.Owned,r=>r.FashionId==10 && r.Placement==null);
        FashionStrength Upgrade()=>new(new SqliteAssetRepository(database,clock),new AssetCatalog(store),config);
        var strength=Upgrade();
        FashionStrengthQuote Price()=>strength.Quote(account,9);
        Reject("fashion_unavailable",()=>strength.Quote(other,9));
        Reject("fashion_unavailable",()=>strength.Quote(account,8));
        Reject("fashion_unavailable",()=>strength.Quote(account,7));
        Assert.Equal("insufficient_copper",Price().Reason);
        rewards.Grant(id,new("test","cost","once"),new([new("copper",20)],[]));
        Assert.Equal("insufficient_materials",Price().Reason);
        rewards.Grant(id,new("test","stones","once"),new([],[new(10015,4)]));
        var quote=Price();
        Assert.Null(quote.Reason);
        Assert.Equal(6,quote.Limit);
        Assert.Equal(5,quote.Cost);
        var step=new StrengthenFashion(9,1,quote.Revision,quote.ConfigRevision,Guid.NewGuid());
        Reject("stale_fashion",()=>strength.Apply(account,step with {Level=2}));
        Reject("catalog_changed",()=>strength.Apply(account,step with {ConfigRevision=rev}));
        Change("UPDATE characters SET level=1 WHERE id=$id");
        Reject("level_locked",()=>strength.Apply(account,step));
        Change("UPDATE characters SET level=3 WHERE id=$id");
        Change("CREATE TRIGGER stop_raise BEFORE UPDATE OF level ON wardrobe_grants BEGIN SELECT RAISE(ABORT,'fixture'); END;");
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>strength.Apply(account,step));
        Assert.Equal(quote,Price());
        Change("DROP TRIGGER stop_raise");
        var receipt=strength.Apply(account,step);
        Assert.Equal(new FashionStrengthResult(9,2,step.Revision+1,10015,2,2,5,15),receipt);
        strength=Upgrade();
        Assert.Equal(receipt,strength.Apply(account,step));
        Reject("request_conflict",()=>strength.Apply(account,step with {FashionId=10}));
        Reject("stale_profile",()=>strength.Apply(account,step with {RequestId=Guid.NewGuid()}));
        Assert.Equal(2,Read().Wardrobe!.Owned.Single(r=>r.FashionId==9).Level);
        Assert.Equal(10,Price().Cost);
        Assert.Equal(2,Price().Held);
        var next=step with {Revision=receipt.Revision,RequestId=Guid.NewGuid(),Level=2};
        Assert.Equal(0,strength.Apply(account,next).Remaining);
        Assert.Equal(5,Read().Copper);
        Assert.Equal(0,Price().Held);
        Change("UPDATE wardrobe_grants SET level=6 WHERE character_id=$id AND fashion_id=9");
        Assert.Equal("strength_limit",Price().Reason);
        Reject("strength_limit",()=>strength.Apply(account,next with {RequestId=Guid.NewGuid(),Level=6,Revision=Price().Revision}));
        // A box is an inventory item. Ownership is created only by consuming
        // one real stack and recording its reward origin in the same transaction.
        var boxes=new DirectUseRule[] {
            new(20001,1,null,null,"choice",[new(26,9,1),new(26,10,1)],10){WardrobeRevision=rev},
            new(20002,1,null,false,"fixedUnrestricted",[new(26,9,1)]){WardrobeRevision=rev}};
        var boxJson=System.Text.Json.JsonSerializer.Serialize(boxes);
        var directHash=Hash(boxJson);
        using (var db=store.Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO catalog_revisions VALUES($r,'synthetic','direct');
                INSERT INTO direct_use_rules VALUES($r,$json);
                INSERT INTO active_config VALUES('direct_use',$r);
                """,("$r",directHash),("$json",boxJson));
            tx.Commit();
        }
        rewards.Grant(second.Uid,new("test","wardrobe-box","once"),new([],[new(20001,2),new(20002,1)]));
        LocalProfile Second()=>Start().ForClient(repo.Read(other)!);
        var initial=Second();
        var pick=new UseDirectItem(20001,1,initial.Revision,directHash,Guid.NewGuid(),ChoiceIndex:1);
        Reject("invalid_choice",()=>Inventory.Use(other,pick with {ChoiceIndex=2}));
        Reject("fashion_single_only",()=>Inventory.Use(other,pick with {Count=2}));
        Assert.Empty(Second().Wardrobe!.Owned);
        Assert.Equal(initial.Revision,Second().Revision);
        var selected=Inventory.Use(other,pick);
        Assert.Equal(1,selected.Remaining);
        Assert.Equal(selected,Inventory.Use(other,pick));
        var right=Assert.Single(Second().Wardrobe!.Owned);
        Assert.Equal(10,right.FashionId);
        Assert.Equal(1,right.Level);
        Assert.False(right.Visual || right.Attribute);
        Assert.Null(right.ExpiresAt);
        var duplicate=pick with {RequestId=Guid.NewGuid(),Revision=selected.Revision};
        Reject("fashion_already_owned",()=>Inventory.Use(other,duplicate));
        Assert.Equal(selected.Revision,Second().Revision);
        var fixedBox=new UseDirectItem(20002,1,selected.Revision,directHash,Guid.NewGuid());
        Assert.Equal(0,Inventory.Use(other,fixedBox).Remaining);
        var claimed=Second();
        Assert.Equal(2,claimed.Wardrobe!.Owned.Count);
        var placed=Start().ChangeBook(other,new(1,1004,10,0,claimed.Revision,Hash(book)));
        Assert.Equal(10,Assert.Single(Second().Wardrobe!.BrightBook!).FashionId);
        Assert.Equal(placed.Revision,Second().Revision);
        var inventory=new TranKyLoanThe.GameServer.Modules.Inventory.ItemBag(new SqliteInventoryReader(database),catalog);
        var left=Assert.Single(inventory.Read(other).Items);
        Assert.Equal(20001,left.TemplateId);
        Assert.Equal(1,left.Quantity);
        Assert.Equal(2,left.Choices!.Length);
        Change("UPDATE wardrobe_grants SET catalog_revision=lower(hex(zeroblob(32))) WHERE character_id=$id");
        Assert.Null(Read().Wardrobe);
        Reject("wardrobe_unavailable",()=>wardrobe.Select(account,Choose(9)));
        using var connection=store.Open();
        using var change=connection.BeginTransaction();
        Execute(connection,change,"UPDATE wardrobe_rules SET rules_json='{}'");
        change.Commit();
        Assert.Throws<InvalidDataException>(()=>Start());
    }
}
