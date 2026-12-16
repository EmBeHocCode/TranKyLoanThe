using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Campaign;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SimulatedWinArchivesOnePrivateReplayWithTheOriginalReceipt(bool mapped)
    {
        // Synthetic one-wave trial, unrelated to the actual stage templates.
        const string legacy="""
            {"skills":[{"id":12,"type":2,"channel":1,"children":[],"before":[],"after":[],"growth":[],
              "initial":[[1,70]],"phases":[],"target":{"id":102,"type":1,"area":3,"removeCaster":0,"range":[]},
              "attack":{"damageType":1,"skipCrit":1,"skipDodge":1,"skipParry":1,"special":0,"replaceBase":0}}],
             "buffs":[],"damage":{"critical":[1,1,0,10000,0,0],"hit":[1,1,0,10000,0,0],"parry":[1,1,0,10000],
               "physical":[1,1],"spell":[1,1],"commonTeam":[10000],"rageTeam":[10000],"floatingDamage":0,
               "shatterDefense":0,"environmentLimit":0,"dodgeReduction":0}}
            """;
        string rules=mapped ? legacy[..^1]+",\"grid\":[6,0,24,8,11,17]}" : legacy;
        static string Hash(string text)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        var skills=Hash(rules);
        var chapters=new CampaignRules([new(1000,1,0,null,null,[new(100001,1)]),
            new(1001,1,1,null,null,[new(102,3,MaxStars:3,WinCost:5,NormalPlayerReward:0)]),
            new(2001,2,1,null,[1001],[new(104,3)])],null);
        var config=new SqliteDatabase(path+".catalog.sqlite3");
        using (var db=config.Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO campaign_rules VALUES($r,$stages);
                INSERT INTO active_config VALUES('campaign',$r);
                INSERT INTO catalog_revisions VALUES($skills,'synthetic','test');
                INSERT INTO battle_skill_rules VALUES($skills,$rules);
                INSERT INTO active_config VALUES('battle_skills',$skills);
                """,("$r",Revision),("$stages",JsonSerializer.Serialize(chapters)),("$skills",skills),("$rules",rules));
            tx.Commit();
        }
        Change($"""
            UPDATE campaign_state SET catalog_revision='{Revision}' WHERE character_id=$id;
            INSERT INTO campaign_chapters VALUES($id,1001,0);
            INSERT INTO campaign_attempts VALUES($id,1001,102,0,0,2000);
            UPDATE wallet_balances SET balance=100 WHERE character_id=$id AND currency_id='execution';
            """);
        var clock=new GameClock(1000);
        var gates=new FormationPolicyCatalog(config);
        CampaignService Service()=>new(new SqliteCampaignReader(database,clock),new AssetCatalog(config),
            new SqliteAssetRepository(database,clock),new ConfigCatalog(path+".catalog.sqlite3"),gates);
        var board=formation.PlaceStarter(account,1,1);
        var hero=Assert.Single(profiles.ReadRoster(account).Heroes).Id;
        var request=new ResolvedVictory(Guid.NewGuid(),id,board.Revision,Revision,1001,102,[hero,0,0,0,0,0],2,0);
        WaveFighter Member(int key,bool enemy)=>new(key,6,enemy,100,100,0,100,1,key,false,
            10000,0,0,0,0,0,new(),new WaveSkill(12,1),null);
        var start=new WaveStart(1,3,false,true,[123],1,[Member(10,false),Member(20,true)]);
        var mapping=new Dictionary<int,long>{{10,hero}};
        VictoryReceipt Run(WaveStart s)=>Service().SimulateVictory(account,request,s,skills,mapping);
        if (mapped)
        {
            Reject("battle_lineup_changed",()=>Run(start));
            var original=File.ReadAllText(path+".json");
            void Schedule(int level)
            {
                File.WriteAllText(path+".grid.json",original.Replace("\"fields\":{",
                    "\"fields\":{\"arrangement\":\""+level+"|3,1|6,10|9,11|2,12|5,13|8\",\"max_hero\":\"6\","));
                gates.Initialize(path+".grid.json");
            }
            Schedule(1);
            var receipt=formation.Arrange(account,new(Guid.NewGuid(),board.Revision,gates.BattlePositions()!.Revision,
                [hero,0,0,0,0,0]));
            request=request with {Revision=receipt.Revision};
            WaveStart Move(int position)=>start with {Fighters=[start.Fighters[0] with {Position=position},start.Fighters[1]]};
            Reject("battle_position_unmapped",()=>Run(Move(3)));
            Reject("battle_lineup_changed",()=>Run(Move(0)));
            Reject("battle_grid_unverified",()=>Service().SettleVictory(account,request,
                new([hero],0,0,2,3,false,false,0,0),"unmapped terminal"u8));
            gates.Initialize(path+".json");
            Reject("arrangement_unverified",()=>Run(start));
            Schedule(10);
            Reject("slot_locked",()=>Run(start));
            Schedule(1);
        }
        else
        {
            // An old skill revision may not silently ignore an existing lineup.
            Change($"INSERT INTO formation_slots VALUES($id,'battle',3,{hero})");
            Reject("battle_grid_unverified",()=>Run(start));
            Change("DELETE FROM formation_slots WHERE character_id=$id AND mode='battle'");
        }
        Reject("formation_changed",()=>Service().SimulateVictory(account,request,start,skills,
            new Dictionary<int,long>{{20,hero}}));
        Reject("battle_lost",()=>Run(start with {AttackTurn=2}));
        Reject("unsupported_wave",()=>Run(start with {MoreWaves=true}));
        Reject("replay_unavailable",()=>Service().Replay(account,request.BattleId));
        // Force the last INSERT to fail and prove the whole transaction unwinds.
        Change("""
            CREATE TRIGGER fixture_block BEFORE INSERT ON campaign_replays
              BEGIN SELECT RAISE(ABORT,'fixture replay failure'); END;
            """);
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>Run(start));
        Assert.Empty(Service().History(account,102));
        Assert.Equal(100,profiles.Read(account)!.Execution);
        Assert.Equal(3,Service().Read(account).Chapters[1].Stages[0].Remaining);
        Change("DROP TRIGGER fixture_block");
        var receipts=await Task.WhenAll(Enumerable.Range(0,3).Select(_=>Task.Run(()=>Run(start))));
        Assert.All(receipts,x=>Assert.Equal(new VictoryReceipt(request.Revision+1,1001,102,1,2,0,2,95),x));
        Reject("request_conflict",()=>Run(start with {Seeds=[9]}));
        if (mapped)
        {
            var archived=new SqliteCampaignReader(database,clock).Replay(account,request.BattleId);
            using var boundary=JsonDocument.Parse(archived.Boundary);
            var ally=boundary.RootElement.GetProperty("lineup")[0];
            Assert.Equal(hero,ally.GetProperty("Hero").GetInt64());
            Assert.Equal(3,ally.GetProperty("Cell").GetInt32());
            Assert.Equal(6,ally.GetProperty("Position").GetInt32());
            var next=formation.Arrange(account,new(Guid.NewGuid(),request.Revision+1,gates.BattlePositions()!.Revision,
                [0,hero,0,0,0,0]));
            Assert.Equal(receipts[0],Run(start));
            var replacement=rules.Replace("[6,0,24","[0,6,24");
            using var db=config.Open();
            using var tx=db.BeginTransaction();
            Execute(db,tx,"""
                INSERT INTO catalog_revisions VALUES($new,'synthetic','test');
                INSERT INTO battle_skill_rules VALUES($new,$doc);
                UPDATE active_config SET revision_id=$new WHERE feature='battle_skills';
                """,("$new",Hash(replacement)),("$doc",replacement));
            tx.Commit();
            Assert.Equal(receipts[0],Run(start));
            Reject("battle_catalog_changed",()=>Service().SimulateVictory(account,
                request with {Revision=next.Revision,BattleId=Guid.NewGuid()},start,skills,mapping));
        }
        CharacterMigration.Apply(database);
        var replay=Service().Replay(account,request.BattleId);
        Assert.Equal(102,replay.StageId);
        Assert.Equal([new ReplayPosition(10,false,6,mapped ? 3 : null),new ReplayPosition(20,true,6,null)],
            replay.Positions);
        Assert.Equal(3,replay.Turns.Length);
        Assert.Equal(70,replay.Turns[0].Hits.Single().Damage);
        Assert.True(replay.Turns[^1].After.Single(r=>r.Id==20).Dead);
        var wire=JsonSerializer.Serialize(replay,JsonSerializerOptions.Web);
        foreach (var key in new[]{"seeds","hero","stats","definitions","lineup","revision","draws"})
            Assert.DoesNotContain("\""+key+"\"",wire);
        Reject("replay_unavailable",()=>Service().Replay(other,request.BattleId));
        Assert.True(Assert.Single(Service().History(account,102)).HasReplay);
        Assert.Equal(95,profiles.Read(account)!.Execution);
        using var audit=database.Open();
        using var count=Command(audit,null,"SELECT count(*) FROM campaign_replays");
        Assert.Equal(1L,count.ExecuteScalar());
        using var fk=Command(audit,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
        Change("UPDATE campaign_replays SET boundary=X'01'");
        Reject("replay_invalid",()=>Service().Replay(account,request.BattleId));
        Assert.Equal(95,profiles.Read(account)!.Execution);
    }
}
