using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    [Fact]
    public void GrowthPreviewKeepsTierVisibilityAndReceiptsWithoutGuessingServerTime()
    {
        var config=new ConfigCatalog(path+".catalog.sqlite3");
        var repo=new SqliteRewardRepository(database);
        GrowthRewards Service(string? since)=>new(catalog,config,repo,new RewardSettlement(repo),since);
        // Synthetic policies. The second tier differs by order only, the third by expiry.
        GrowthPrize[] coins=[new(2,0,1),new(1,0,2)];
        GrowthTier[] tiers=[new(1,1,1,coins,[..coins]),new(2,1,2,coins,[..coins.Reverse()]),
            new(3,1,3,[new(4,22102,1,ExpireTime:20)],[new(4,22102,1,ExpireTime:21)]),
            new(4,4,5,coins,[..coins])];
        var rules=new GrowthCatalog(new(4,"20250101000000",tiers),new(){{22102,"item"}});
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO growth_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('growth',$r);
                """,("$r",Revision),("$rules",JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        ImportGate(4,1);
        var preview=Service(null).Read(account);
        Assert.Equal("server_open_time_unverified",preview.BlockReason);
        Assert.Equal(new[]{1,2,3},preview.Entries.Select(e=>e.Id));
        Assert.All(preview.Entries,e=>{ Assert.False(e.CanClaim); Assert.False(e.Supported); });
        Assert.Equal(coins,preview.Entries[0].Reward);
        Assert.False(preview.Entries[0].RewardUnverified);
        Assert.Equal("server_open_time_unverified",preview.Entries[0].Status);
        Assert.All(preview.Entries.Skip(1),e=>{
            Assert.True(e.RewardUnverified);
            Assert.Empty(e.Reward);
            Assert.Equal("level_locked",e.Status);
        });
        var invalid=Service("invalid").Read(account);
        Assert.Equal(preview.ConfigRevision,invalid.ConfigRevision);
        var claim=new ClaimGrowth(1,preview.Revision,preview.ConfigRevision);
        var blocked=Assert.Throws<GameFault>(()=>Service(null).Claim(account,claim));
        Assert.Equal(503,blocked.Status);
        Assert.Equal("server_open_time_unverified",blocked.Code);
        Assert.Empty(repo.GrowthState(account).Claimed);
        Assert.Equal(preview.Revision,profiles.Read(account)!.Revision);
        Assert.Equal(0,profiles.Read(account)!.Gold);
        var known=Service("20250101000000");
        var active=known.Read(account);
        Assert.Null(active.BlockReason);
        Assert.NotEqual(preview.ConfigRevision,active.ConfigRevision);
        Assert.NotEqual(preview.ConfigRevision,Service("20250101000001").Read(account).ConfigRevision);
        Assert.Equal("ready",active.Entries[0].Status);
        Reject("catalog_changed",()=>known.Claim(account,claim));
        var receipt=known.Claim(account,claim with {ConfigRevision=active.ConfigRevision});
        var again=Service(null).Read(account);
        Assert.Equal("claimed",again.Entries.Last().Status);
        Assert.True(again.Entries.Last().Claimed);
        Assert.Equal(receipt.Revision,again.Revision);
        Assert.False(Service(null).Read(other).Entries[0].Claimed);
        Change("UPDATE characters SET level=4 WHERE id=$id");
        Assert.Equal(new[]{2,3,4,1},Service(null).Read(account).Entries.Select(e=>e.Id));
        Assert.Equal("item_expired",known.Read(account).Entries.Single(e=>e.Id==3).Status);
    }
}
