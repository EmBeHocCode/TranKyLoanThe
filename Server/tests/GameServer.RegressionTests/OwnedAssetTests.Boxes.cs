using TranKyLoanThe.GameServer.Modules.Inventory;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    [Fact]
    public async Task BatchPreviewFreezesCountsAndRollsBackEveryBoxBeforeRetry()
    {
        var bag=new ItemBag(new SqliteInventoryReader(database),catalog);
        rewards.Grant(id,new("test","batch","1"),new([], [new(20001,3),new(20002,2),new(20003,1)]));
        var before=bag.Read(account);
        Assert.Null(before.BoxPreview);
        DirectUseRule[] rules=[
            new(20001,1,null,false,"fixedUnrestricted",[new(2,0,2),new(4,20002,1)]),
            new(20002,1,null,false,"fixedUnrestricted",[new(4,10010,2)]),
            new(20003,1,null,false,"fixedUnrestricted",[new(1,0,10)])];
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO direct_use_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('direct_use',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(
                    new {Rules=rules,Boxes=new BoxPolicy(2,[20001,20002,20003])})));
            tx.Commit();
        }
        var view=bag.Read(account);
        Assert.Equal(2,view.BoxLimit);
        Assert.Equal(new StackSelection[]{new(20001,3),new(20002,2)},view.BoxPreview);
        var request=new OpenBoxes(view.BoxPreview!,view.Revision,Revision,Guid.NewGuid());
        Reject("box_preview_changed",()=>Inventory.Open(other,request with {Revision=bag.Read(other).Revision}));
        Reject("catalog_changed",()=>Inventory.Open(account,request with {ConfigRevision=new('c',64)}));
        Reject("invalid_boxes",()=>Inventory.Open(account,request with {Stacks=[new(20001,3),new(20001,3)]}));
        Reject("box_preview_changed",()=>Inventory.Open(account,request with {Stacks=[new(20001,1)]}));
        Reject("box_preview_changed",()=>Inventory.Open(account,request with {Stacks=[..request.Stacks,new(20003,1)]}));
        Change("INSERT INTO inventory_stacks VALUES($id,10010,9223372036854775807)");
        Reject("balance_limit",()=>Inventory.Open(account,request));
        Assert.Equal(0,profiles.Read(account)!.Gold);
        Assert.Equal(view.BoxPreview,bag.Read(account).BoxPreview);
        Change("UPDATE inventory_stacks SET quantity=1 WHERE character_id=$id AND item_template_id=10010");
        var results=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Inventory.Open(account,request))));
        Assert.All(results,r=>Assert.Equal(new BoxReceipt(view.Revision+1,2,5),r));
        var after=bag.Read(account);
        Assert.Equal(6,profiles.Read(account)!.Gold);
        Assert.Equal(5,after.Items.Single(i=>i.TemplateId==10010).Quantity);
        Assert.Equal(new StackSelection[]{new(20002,3),new(20003,1)},after.BoxPreview);
        Reject("stale_profile",()=>Inventory.Open(account,request with {RequestId=Guid.NewGuid()}));
        Reject("request_conflict",()=>Inventory.Open(account,request with {Stacks=after.BoxPreview!}));
        using var conn=database.Open();
        using var check=Command(conn,null,"SELECT COUNT(*) FROM reward_grants WHERE source_kind='open_boxes'");
        Assert.Equal(2L,check.ExecuteScalar());
    }
}
