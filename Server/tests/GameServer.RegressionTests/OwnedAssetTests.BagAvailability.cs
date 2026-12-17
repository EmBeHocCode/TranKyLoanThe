using System.Text.Json;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Modules.Inventory;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    [Fact]
    public void BagAvailabilitySeparatesOwnedPillsFromUsableLotsAtTheExpiryBoundary()
    {
        // Synthetic balances, quantities and times. Only these fixtures receive items.
        var time=new GameClock(1000);
        var bag=new ItemBag(new SqliteInventoryReader(database,time),catalog);
        var service=new AssetInventory(new SqliteAssetRepository(database,time),catalog);
        var grant=new RewardSettlement(new SqliteRewardRepository(database,time));
        Assert.True(grant.Grant(id,new("fixture","regular","1"),new([],[new(22102,2)])));
        Assert.True(grant.Grant(id,new("fixture","timed","1"),new([],[new(22102,3,ExpireTime:1001)])));
        Assert.True(grant.Grant(id,new("fixture","timed","2"),new([],[new(22102,4,ExpireTime:1002)])));
        var held=bag.Read(account);
        Assert.Null(held.UseRevision);
        Assert.All(held.Items,i=>Assert.Null(i.UseMax));
        time.Now=1002;
        var notConfigured=bag.Read(account);
        var expired=notConfigured.Items.Single(i=>i.ExpireTime==1001);
        Assert.Equal("item_expired",expired.UseBlock);
        Assert.Equal(0,expired.UseMax);
        Assert.Null(notConfigured.Items.Single(i=>i.ExpireTime==1002).UseMax);
        DirectUseRule[] rules=[new(22102,2,null,false,"fixedUnrestricted",[new(14,0,25)])];
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO direct_use_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('direct_use',$r);
                """,("$r",Revision),("$rules",JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        Assert.All(bag.Read(account).Items,i=>Assert.Equal(0,i.UseMax));
        Change("UPDATE characters SET level=2 WHERE id=$id");
        var available=bag.Read(account);
        Assert.Equal(9,available.Items.Sum(i=>i.Quantity));
        Assert.Equal(6,available.Items.Sum(i=>i.UseMax));
        var live=available.Items.Single(i=>i.ExpireTime==time.Now);
        Assert.Equal(4,live.UseMax);
        var use=new UseDirectItem(22102,1,available.Revision,Revision,Guid.NewGuid(),LotId:live.LotId);
        Reject("item_expired",()=>service.Use(account,use with {LotId=expired.LotId}));
        var receipt=service.Use(account,use);
        time.Now++;
        Assert.Equal(receipt,service.Use(account,use));
        Reject("stale_profile",()=>service.Use(account,use with {RequestId=Guid.NewGuid()}));
        Reject("item_expired",()=>service.Use(account,use with {Revision=receipt.Revision,RequestId=Guid.NewGuid()}));
        var after=bag.Read(account);
        Assert.Equal(8,after.Items.Sum(i=>i.Quantity));
        Assert.Equal(2,after.Items.Sum(i=>i.UseMax));
        Assert.All(after.Items.Where(i=>i.LotId!=null),i=>Assert.Equal("item_expired",i.UseBlock));
        Assert.Equal(125,profiles.Read(account)!.Execution);
        Assert.Empty(bag.Read(other).Items);
    }
}
