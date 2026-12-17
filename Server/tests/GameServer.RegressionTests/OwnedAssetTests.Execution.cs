using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    // Synthetic thresholds and seconds only. No reader or player data in this fixture.
    private ExecutionPolicy TestExecutionPolicy(string seconds="10",string schedule="2|105,5|110",
        string version="1.4.4199",object? missing=null,string? digest=null)
    {
        var reader=path+".execution.json";
        var raw=JsonSerializer.SerializeToUtf8Bytes(new {version,missing=missing??new {},tables=new {
            current_config=new[]{new {id=1,stamia_recovertime=seconds,stamia_recover_limit=schedule}}}});
        File.WriteAllBytes(reader,raw);
        return ExecutionRules.Load(reader,digest??Convert.ToHexStringLower(SHA256.HashData(raw)))!;
    }

    [Fact]
    public void ExecutionRecoveryOnlyUsesPinnedCompleteReaderAndInclusiveBands()
    {
        Assert.Null(ExecutionRules.Load(null,null));
        var disabled=new ExecutionRecovery(new SqliteExecutionClock(database),new GameClock(1000));
        Assert.Null(disabled.Read(account)!.ExecutionTick);
        Reject("execution_unavailable",()=>disabled.Recover(account));
        Assert.Throws<InvalidDataException>(()=>TestExecutionPolicy(digest:Revision));
        Assert.Throws<InvalidDataException>(()=>TestExecutionPolicy(version:"1.4.4264"));
        Assert.Throws<InvalidDataException>(()=>TestExecutionPolicy(missing:new[]{"current_config"}));
        Assert.Throws<InvalidDataException>(()=>TestExecutionPolicy(seconds:"0"));
        foreach (var schedule in new[]{"1|1,1|2","2|3,1|4","4|0","-1|4","4|3,","4|3|1"})
            Assert.Throws<InvalidDataException>(()=>TestExecutionPolicy(schedule:schedule));
        var rules=TestExecutionPolicy(missing:Array.Empty<string>());
        Assert.Equal(105,rules.Limit(2));
        Assert.Equal(110,rules.Limit(3));
        Assert.Equal(110,rules.Limit(200));
    }

    [Fact]
    public async Task ExecutionRecoveryPreservesRemainderCapAndOwnershipAcrossRestartAndRaces()
    {
        var time=new GameClock(1001);
        var rules=TestExecutionPolicy();
        var store=new SqliteExecutionClock(database,rules);
        var service=new ExecutionRecovery(store,time);
        Assert.Null(service.Read("unknown"));
        Reject("missing_character",()=>service.Recover("unknown"));
        var start=service.Recover(account);
        Assert.Equal(1001,start.ExecutionTick);
        Assert.Equal(1001,start.ExecutionServerTime);
        Assert.Equal(105,start.ExecutionLimit);
        Assert.Equal(10,start.ExecutionInterval);
        Assert.Equal(rules.Revision,start.ExecutionRevision);
        Assert.Equal(100,start.Execution);
        var characters=new SqliteCharacterRepository(database,time,store);
        var snapshot=characters.ReadFormationSnapshot(account);
        Assert.Equal(start.ExecutionTick,snapshot.Profile.ExecutionTick);
        Assert.Equal(start.ExecutionRevision,snapshot.Profile.ExecutionRevision);
        Assert.Equal(start.ExecutionTick,characters.SetHeadFrame(account,0,start.Revision).ExecutionTick);
        time.Now=1010;
        Assert.Equal(start.Revision,service.Recover(account).Revision);
        time.Now=1025;
        var attempts=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>service.Recover(account))));
        Assert.All(attempts,p=>{
            Assert.Equal(102,p.Execution);
            Assert.Equal(1021,p.ExecutionTick);
            Assert.Equal(start.Revision+1,p.Revision);
        });
        CharacterMigration.Apply(database);
        var restart=new ExecutionRecovery(new SqliteExecutionClock(new SqliteDatabase(path),rules),time);
        time.Now=1010;
        Assert.Equal(1021,restart.Recover(account).ExecutionTick);
        time.Now=1031;
        Assert.Equal(103,new SqliteWalletReader(database,time,store).Read(account).Balances["execution"]);
        time.Now=1041;
        Assert.Equal(104,new SqliteCampaignReader(database,time,store).Read(account).Execution);
        time.Now=1304;
        var full=restart.Recover(account);
        Assert.Equal(105,full.Execution);
        Assert.Equal(1301,full.ExecutionTick);
        Assert.Equal(100,restart.Recover(other).Execution);
        Change("UPDATE wallet_balances SET balance=123 WHERE character_id=$id AND currency_id='execution'");
        time.Now=1399;
        var excess=restart.Recover(account);
        Assert.Equal(123,excess.Execution);
        Assert.Equal(full.Revision,excess.Revision);
        Assert.Equal(1391,excess.ExecutionTick);
        time.Now=1500;
        var changed=new ExecutionRecovery(new SqliteExecutionClock(database,TestExecutionPolicy("3","1|200")),time);
        var first=changed.Recover(account);
        Assert.Equal(1500,first.ExecutionTick);
        Assert.Equal(123,first.Execution);
        time.Now+=3;
        Assert.Equal(124,changed.Recover(account).Execution);
    }

    [Fact]
    public async Task ExecutionRecoveryPrecedesPillCreditAndSharesItsReceiptAndRollback()
    {
        var time=new GameClock(1000);
        var store=new SqliteExecutionClock(database,TestExecutionPolicy());
        var service=new ExecutionRecovery(store,time);
        var inventory=new SqliteAssetRepository(database,time,store);
        // Synthetic holdings only. No acquisition rule is inferred from these fixtures.
        Change("""
            UPDATE wallet_balances SET balance=104 WHERE character_id=$id AND currency_id='execution';
            INSERT INTO inventory_stacks VALUES($id,22102,3);
            """);
        var before=service.Recover(account);
        var rules=new Dictionary<int,DirectUseRule>{
            [22102]=new(22102,2,null,false,"fixedUnrestricted",[new(14,0,25)])};
        var use=new UseDirectItem(22102,2,before.Revision,Revision,Guid.NewGuid());
        DirectUseResult Submit(UseDirectItem request)=>inventory.Use(account,request,Revision,rules);
        long Scalar(string sql)
        {
            using var db=database.Open();
            using var cmd=SqliteDatabase.Command(db,null,sql,("$id",id));
            return (long)cmd.ExecuteScalar()!;
        }
        time.Now=1024;
        Reject("direct_use_locked",()=>Submit(use));
        Change("""
            UPDATE characters SET level=2 WHERE id=$id;
            CREATE TRIGGER reject_pill BEFORE INSERT ON asset_receipts WHEN NEW.operation='direct_use'
            BEGIN SELECT RAISE(ABORT,'synthetic receipt failure'); END;
            """);
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>Submit(use));
        Assert.Equal(104,profiles.Read(account)!.Execution);
        Assert.Equal(1000,Scalar("SELECT last_tick FROM execution_clock WHERE character_id=$id"));
        Assert.Equal(3,Scalar("SELECT quantity FROM inventory_stacks WHERE character_id=$id AND item_template_id=22102"));
        Assert.Equal(0,Scalar("SELECT count(*) FROM reward_grants WHERE character_id=$id"));
        Change("DROP TRIGGER reject_pill");
        var receipts=await Task.WhenAll(Enumerable.Range(0,3).Select(_=>Task.Run(()=>Submit(use))));
        Assert.All(receipts,r=>Assert.Equal(new DirectUseResult(before.Revision+1,22102,2,1),r));
        Assert.Equal(155,profiles.Read(account)!.Execution); // min(104+2,105)+50
        Assert.Equal(1020,Scalar("SELECT last_tick FROM execution_clock WHERE character_id=$id"));
        Assert.Equal(155,Scalar("SELECT result_balance FROM economy_entries WHERE character_id=$id AND asset_id='execution'"));
        time.Now=1059;
        Reject("stale_profile",()=>Submit(use with {RequestId=Guid.NewGuid()}));
        Reject("request_conflict",()=>Submit(use with {Count=1}));
        Assert.Equal(receipts[0],Submit(use));
        Assert.Equal(1020,Scalar("SELECT last_tick FROM execution_clock WHERE character_id=$id"));
        var last=Submit(use with {RequestId=Guid.NewGuid(),Count=1,Revision=receipts[0].Revision});
        Assert.Equal(0,last.Remaining);
        var profile=service.Recover(account);
        Assert.Equal(180,profile.Execution); // Above the cap, consume a whole pill and never clamp.
        Assert.Equal(1050,profile.ExecutionTick);
        Assert.Equal(before.Revision+2,profile.Revision);
        Assert.Equal(100,profiles.Read(other)!.Execution);
    }

    [Fact]
    public void ExecutionRecoverySettlesOnlyTheChosenRewardAndOneBatchBoundary()
    {
        var time=new GameClock(1000);
        var store=new SqliteExecutionClock(database,TestExecutionPolicy());
        var inventory=new SqliteAssetRepository(database,time,store);
        var rules=new Dictionary<int,DirectUseRule>{
            [20001]=new(20001,1,null,null,"choice",[new(1,0,2),new(14,0,8)],BagInputLimit:3),
            [20002]=new(20002,1,null,false,"fixedUnrestricted",[new(14,0,10)]),
            [20003]=new(20003,1,null,false,"fixedUnrestricted",[new(14,0,7)])};
        Change("INSERT INTO inventory_stacks VALUES($id,20001,1),($id,20002,2),($id,20003,1)");
        var before=store.Read(account,time)!;
        time.Now=1075;
        var copper=inventory.Use(account,new(20001,1,before.Revision,Revision,Guid.NewGuid(),ChoiceIndex:0),Revision,rules);
        Assert.Equal(100,profiles.Read(account)!.Execution);
        var open=new OpenBoxes([new(20002,2),new(20003,1)],copper.Revision,Revision,Guid.NewGuid());
        BoxReceipt Submit()=>inventory.OpenBoxes(account,open,(Revision,rules,new BoxPolicy(2,[20002,20003])));
        var receipt=Submit();
        Assert.Equal(receipt,Submit());
        var after=store.Read(account,time)!;
        Assert.Equal(132,after.Execution);
        Assert.Equal(1070,after.ExecutionTick);
        Assert.Equal(copper.Revision+1,after.Revision);
    }

    [Fact]
    public void ExecutionRecoveryAndVictoryChargeShareRollbackRevisionAndRetry()
    {
        var time=new GameClock(1000);
        var store=new SqliteExecutionClock(database,TestExecutionPolicy());
        var service=new ExecutionRecovery(store,time);
        var inventory=new SqliteAssetRepository(database,time,store);
        var hero=Assert.Single(profiles.ReadRoster(account).Heroes).Id;
        var board=formation.PlaceStarter(account,1,1);
        Change("""
            UPDATE wallet_balances SET balance=4 WHERE character_id=$id AND currency_id='execution';
            INSERT INTO campaign_chapters VALUES($id,1001,0);
            INSERT INTO campaign_attempts VALUES($id,1001,102,0,0,2000);
            """);
        var report=new ResolvedVictory(Guid.NewGuid(),id,board.Revision,Revision,1001,102,[hero,0,0,0,0,0],2,0);
        Assert.Equal(4,service.Recover(account).Execution);
        time.Now=1013;
        VictoryReceipt Post(int cost)=>inventory.SettleVictory(account,report,Revision,
            (snapshot,_,_,_)=>new VictoryUpdate(1,2,0,cost,2,null));
        Reject("insufficient_execution",()=>Post(6));
        Assert.Equal(4,profiles.Read(account)!.Execution);
        var receipt=Post(5);
        Assert.Equal(0,receipt.Execution);
        Assert.Equal(board.Revision+1,receipt.Revision);
        Assert.Equal(receipt,Post(5));
        Assert.Equal(1010,service.Recover(account).ExecutionTick);
        time.Now=1020;
        Assert.Equal(1,service.Recover(account).Execution);
    }
}
