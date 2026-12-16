using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Campaign;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    [Fact]
    public void DailyWindowMatchesTimeManagerAndPreservesStars()
    {
        using var samples=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "Fixtures","campaign-cost.fixture.json")));
        foreach (var row in samples.RootElement.GetProperty("refreshCases").EnumerateArray())
        {
            long expiry=GameCalendar.Boundary(row[0].GetInt64());
            Assert.Equal(row[1].GetInt64(),expiry);
            int limit=row[2].GetInt32(),stars=row[3].GetInt32();
            var rules=new CampaignRules([new(1000,1,0,null,null,[new(100001,1)]),
                new(1001,1,1,null,null,[new(102,limit,MaxStars:3),new(103,3)]),
                new(2001,2,50,null,null,[new(104,3)])],null);
            var snapshot=new CampaignSnapshot(1,1,0,null,Revision,new(){{1001,stars==0 ? 0 : 1}},[])
                {DailyUntil=expiry};
            if (stars>0) snapshot.Best[102]=new(1001,stars,0,Revision);
            var view=CampaignService.Evaluate(snapshot,(Revision,rules));
            Assert.Equal(expiry,view.AttemptsValidUntil);
            Assert.Null(view.Chapters[0].Stages[0].Remaining);
            Assert.Equal(limit,view.Chapters[1].Stages[0].Remaining);
            Assert.Equal(stars,view.Chapters[1].Stages[0].Stars??0);
            Assert.Equal(stars>0 ? 3 : (int?)null,view.Chapters[1].Stages[1].Remaining);
            Assert.Null(view.Chapters[2].Stages[0].Remaining);
        }
    }

    [Fact]
    public void ManagedAttemptsRollOnceOnSpendAndKeepLegacyCharactersUntouched()
    {
        SeedWave(false);
        var clock=new GameClock(57599);
        var config=new ConfigCatalog(path+".catalog.sqlite3");
        config.Initialize(null);
        var characters=new CharacterService(new SqliteCharacterRepository(database,clock),config,catalog);
        var user=new SqliteAccountStore(path).CreatePlayer("newdaily","fixture-hash").Id;
        var owner=characters.Create(user,1,"Minh");
        var board=formation.PlaceStarter(user,1,1);
        var main=Assert.Single(profiles.ReadRoster(user).Heroes).Id;
        CampaignService Service()=>new(new SqliteCampaignReader(database,clock),catalog,
            new SqliteAssetRepository(database,clock),config);
        CampaignStage Read()=>Service().Read(user).Chapters.Single(c=>c.Id==1001).Stages[0];
        VictoryReceipt Post(ResolvedVictory result)=>Service().SettleVictory(user,result,
            new([main],0,0,2,10,false,false,0,0),"synthetic daily victory"u8);
        long CounterRows()
        {
            using var db=database.Open();
            using var query=Command(db,null,"SELECT count(*) FROM campaign_attempts WHERE character_id=$id",("$id",owner.Uid));
            return (long)query.ExecuteScalar()!;
        }
        Assert.Equal(3,Read().Remaining);
        Assert.Equal(0,CounterRows());
        Assert.Null(Service().Read(account).AttemptsValidUntil);
        Assert.Null(Service().Read(account).Chapters[1].Stages[0].Remaining);
        Assert.Null(Service().Read(other).AttemptsValidUntil);
        var first=new ResolvedVictory(Guid.NewGuid(),owner.Uid,board.Revision,Revision,1001,102,
            [main,0,0,0,0,0],3,0,AttemptsValidUntil:57600);
        Reject("campaign_window_changed",()=>Post(first with {AttemptsValidUntil=null}));
        var receipt=Post(first);
        Assert.Equal(2,receipt.Remaining);
        Assert.Equal(1,CounterRows());
        Assert.Equal(95,receipt.Execution);
        CharacterMigration.Apply(database);
        Assert.Equal(2,Read().Remaining);
        var late=first with {BattleId=Guid.NewGuid(),Revision=receipt.Revision};
        clock.Now=57600;
        Assert.Equal(receipt,Post(first));
        Reject("campaign_window_changed",()=>Post(late));
        Assert.Equal(3,Read().Remaining);
        Assert.Equal(3,Read().Stars);
        Assert.Equal(144000,Service().Read(user).AttemptsValidUntil);
        Assert.Equal(57600,Service().Read(user).ServerTime);
        var next=late with {AttemptsValidUntil=144000,Stars=1};
        Change($"UPDATE wallet_balances SET balance=4 WHERE character_id={owner.Uid} AND currency_id='execution'");
        Reject("insufficient_execution",()=>Post(next));
        Assert.Equal(3,Read().Remaining);
        Assert.Single(Service().History(user,102));
        clock.Now=57599;
        Assert.Equal(2,Read().Remaining); // the failed rollover was rolled back
        clock.Now=57600;
        Change($"UPDATE wallet_balances SET balance=95 WHERE character_id={owner.Uid} AND currency_id='execution'");
        var second=Post(next);
        Assert.Equal((2,3,90L),(second.Remaining,second.BestStars,second.Execution));
        Assert.Equal(second,Post(next));
        Assert.Equal(1,CounterRows());
        var third=Post(next with {BattleId=Guid.NewGuid(),Revision=second.Revision});
        var fourth=Post(next with {BattleId=Guid.NewGuid(),Revision=third.Revision});
        Assert.Equal(0,fourth.Remaining);
        Reject("no_attempts",()=>Post(next with {BattleId=Guid.NewGuid(),Revision=fourth.Revision}));
        Assert.Equal(80,profiles.Read(user)!.Execution);
        clock.Now=57599;
        Reject("campaign_window_mismatch",()=>Read());
        clock.Now=144000+86400*5;
        Assert.Equal(3,Read().Remaining);
        Assert.Equal(4,Service().History(user,102).Length);
        Assert.Equal(owner.Uid,characters.Create(user,1,"Minh").Uid);
        Assert.Null(Service().Read(other).AttemptsValidUntil);
    }
}
