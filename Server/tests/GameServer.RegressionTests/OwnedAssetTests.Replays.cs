using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Campaign;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    private static string WaveHash(string text)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [Fact]
    public void CampaignPricesUseTheOwnerSnapshotAndMatchLuaBatchLabels()
    {
        using var samples=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "Fixtures","campaign-cost.fixture.json")));
        foreach (var row in samples.RootElement.GetProperty("cases").EnumerateArray())
        {
            int win=row[0].GetInt32(),entry=row[1].GetInt32(),left=row[3].GetInt32(),stars=row[4].GetInt32();
            var rules=new CampaignRules([new(1000,1,0,null,null,[new(100001,1,WinCost:5)]),
                new(1001,1,1,null,null,[new(102,99,MaxStars:3,WinCost:win,EntryCost:entry),new(103,3,WinCost:9)]),
                new(2001,2,50,null,null,[new(104,3,WinCost:10)])],null);
            var state=new CampaignSnapshot(7,1,0,null,Revision,new(){{1001,stars==0 ? 0 : 1}},
                new(){{102,new(1001,0,99-left)}}){Execution=row[2].GetInt64()};
            if (stars>0) state.Best[102]=new(1001,stars,0,Revision);
            var view=CampaignService.Evaluate(state,(Revision,rules));
            Assert.Equal("ok",view.Status);
            Assert.Null(view.Chapters[0].Stages[0].Quote);
            Assert.Null(view.Chapters[2].Stages[0].Quote);
            var quote=Assert.IsType<StageQuote>(view.Chapters[1].Stages[0].Quote);
            Assert.Equal(win-entry,quote.WinRemainder);
            Assert.Equal(row[5].GetBoolean(),quote.Affordable);
            Assert.Equal(row[6].Deserialize<int?>(),quote.SweepLabel);
            var unknown=CampaignService.Evaluate(state with {Execution=null},(Revision,rules));
            Assert.Null(unknown.Chapters[1].Stages[0].Quote!.Affordable);
            Assert.Null(unknown.Chapters[1].Stages[0].Quote!.SweepLabel);
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void SweepPreviewsUseSnapshotStockAndOrderedGatesWithoutCharging(int stars)
    {
        SeedWave(false,sweepItem:10010);
        var clock=new GameClock(1000);
        var gates=new ConfigCatalog(path+".catalog.sqlite3");
        var reader=new SqliteCampaignReader(database,clock);
        var service=new CampaignService(reader,catalog,new SqliteAssetRepository(database,clock),gates);
        var board=formation.PlaceStarter(account,1,1);
        var hero=Assert.Single(profiles.ReadRoster(account).Heroes).Id;
        var win=service.SettleVictory(account,new(Guid.NewGuid(),id,board.Revision,Revision,1001,102,
            [hero,0,0,0,0,0],stars,0),new([hero],0,0,2,10,false,false,0,0),"synthetic sweep prerequisite"u8);
        StageQuote Read()=>service.Read(account).Chapters.Single(c=>c.Id==1001).Stages.Single().Quote!;
        Assert.Null(Read().Sweep);
        Change($"INSERT INTO inventory_stacks VALUES({profiles.Read(other)!.Uid},10010,7)");
        Assert.False(reader.Read(account,10010).HasSweepTicket);
        Assert.True(reader.Read(other,10010).HasSweepTicket);
        Assert.Null(reader.Read(account).HasSweepTicket);
        void Configure(int batch,int single,int quick)
        {
            File.WriteAllText(path+".gates.json",JsonSerializer.Serialize(new {version="1.4.4199",
                function_node=new[]{new {id=46,require_lv=batch},new {id=45,require_lv=single},new {id=288,require_lv=quick}}}));
            gates.Initialize(path+".gates.json");
        }
        string Reason(SweepCheck check)=>check.RequiredLevel is int level ? $"{check.Status}:{level}" : check.Status;
        using var samples=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
            "Fixtures","campaign-cost.fixture.json")));
        foreach (var row in samples.RootElement.GetProperty("sweepCases").EnumerateArray())
        {
            int N(int i)=>row[i].GetInt32();
            if (N(0)!=stars) continue;
            Configure(N(1),N(2),N(3));
            Change($"UPDATE wallet_balances SET balance={N(4)} WHERE character_id=$id AND currency_id='execution'");
            Change("DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=10010");
            if (N(5)>0) Change($"INSERT INTO inventory_stacks VALUES($id,10010,{N(5)})");
            var quote=Read();
            Assert.Equal(row[6].GetString(),Reason(quote.Sweep!));
            Assert.Equal(row[7].GetString(),Reason(quote.QuickSweep!));
            Assert.Equal(N(4),profiles.Read(account)!.Execution);
            Assert.Equal(N(5)>0,reader.Read(account,10010).HasSweepTicket);
            Assert.Equal(win.Revision,profiles.Read(account)!.Revision);
        }
        Change("""
            DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=10010;
            INSERT INTO reward_grants VALUES($id,'fixture','ticket','once','fixture',900);
            INSERT INTO inventory_lots(character_id,item_template_id,quantity,acquired_at,expires_at,source_kind,source_key,period_key)
              VALUES($id,10010,1,900,2000,'fixture','ticket','once');
            """);
        Assert.Null(reader.Read(account,10010).HasSweepTicket);
        if (stars==3) Assert.Equal("ticket_unverified",Read().Sweep!.Status);
        Assert.Single(service.History(account,102));
        Change("UPDATE campaign_attempts SET valid_until=1000 WHERE character_id=$id");
        Assert.Null(Read().Sweep);
        Assert.Null(Read().QuickSweep);
    }

    private string SeedWave(bool mapped,bool heroRules=false,int? entryCost=2,int? requiredLevel=1,int? reward=0,
        int? sweepItem=null)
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
        if (heroRules)
        {
            var doc=JsonNode.Parse(rules)!;
            var list=doc["skills"]!.AsArray();
            foreach (int skill in new[]{11,13,14,15,16,17,18,19})
            {
                var extra=list[0]!.DeepClone();
                extra["id"]=skill;
                extra["type"]=1;
                extra["rageCost"]=100;
                if (skill==15) extra["children"]=new JsonArray(12);
                if (skill==16) extra["before"]=new JsonArray(41);
                if (skill==17) extra["attack"]=null;
                if (skill==18) extra["target"]=null;
                if (skill==19) extra["channel"]=4;
                list.Add(extra);
            }
            doc["heroes"]=JsonNode.Parse("""[{"templateId":1,"prototypeId":1,"common":12,"angry":11}]""");
            rules=doc.ToJsonString();
        }
        var skills=WaveHash(rules);
        var chapters=new CampaignRules([new(1000,1,0,null,null,[new(100001,1)]),
            new(1001,1,1,null,null,[new(102,sweepItem==null ? 3 : 99,MaxStars:3,WinCost:5,NormalPlayerReward:reward,EntryCost:entryCost,RequiredLevel:requiredLevel)]),
            new(2001,2,1,null,[1001],[new(104,3)])],null,sweepItem);
        var config=new SqliteDatabase(path+".catalog.sqlite3");
        using (var db=config.Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO campaign_rules VALUES($r,$stages);
                INSERT INTO active_config VALUES('campaign',$r);
                INSERT INTO campaign_opponents VALUES($r,$r,102,20,$team);
                INSERT INTO active_config VALUES('campaign_opponents',$r);
                INSERT INTO catalog_revisions VALUES($skills,'synthetic','test');
                INSERT INTO battle_skill_rules VALUES($skills,$rules);
                INSERT INTO active_config VALUES('battle_skills',$skills);
                """,("$r",Revision),("$stages",JsonSerializer.Serialize(chapters)),("$skills",skills),("$rules",rules),
                ("$team",JsonSerializer.Serialize(new[]{new OpponentSlot(1,20,20,12,11)},JsonSerializerOptions.Web)));
            tx.Commit();
        }
        Change($"""
            UPDATE campaign_state SET catalog_revision='{Revision}' WHERE character_id=$id;
            INSERT INTO campaign_chapters VALUES($id,1001,0);
            INSERT INTO campaign_attempts VALUES($id,1001,102,0,0,2000);
            UPDATE wallet_balances SET balance=100 WHERE character_id=$id AND currency_id='execution';
            """);
        return rules;
    }

    [Fact]
    public void MissingOpponentsBlockOnlyAnOtherwiseAccessibleStageWithoutCharging()
    {
        SeedWave(false);
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"DELETE FROM active_config WHERE feature='campaign_opponents'");
            tx.Commit();
        }
        var clock=new GameClock(1000);
        var service=new CampaignService(new SqliteCampaignReader(database,clock),catalog,
            new SqliteAssetRepository(database,clock),new ConfigCatalog(path+".catalog.sqlite3"));
        var starter=formation.PlaceStarter(account,1,1);
        Reject("stage_locked",()=>service.PrepareDeployment(account,999));
        Reject("opponents_unverified",()=>service.PrepareDeployment(account,102));
        Assert.Equal(starter.Revision,profiles.Read(account)!.Revision);
        Assert.Equal(100,profiles.Read(account)!.Execution);
        Assert.Empty(service.History(account,102));
    }

    [Theory]
    [InlineData(null,1,"stage_terms_unverified")]
    [InlineData(2,null,"stage_terms_unverified")]
    [InlineData(2,2,"stage_level_locked")]
    public void DispatchAndSimulationRecheckStageTermsBeforeCharging(int? entry,int? level,string reason)
    {
        var skills=WaveHash(SeedWave(false,entryCost:entry,requiredLevel:level));
        var clock=new GameClock(1000);
        var service=new CampaignService(new SqliteCampaignReader(database,clock),catalog,
            new SqliteAssetRepository(database,clock),new ConfigCatalog(path+".catalog.sqlite3"));
        var starter=formation.PlaceStarter(account,1,1);
        long hero=Assert.Single(profiles.ReadRoster(account).Heroes).Id;
        var request=new ResolvedVictory(Guid.NewGuid(),id,starter.Revision,Revision,1001,102,[hero,0,0,0,0,0],2,0);
        WaveFighter Member(int key,bool enemy)=>new(key,6,enemy,100,100,0,100,1,key,false,
            10000,0,0,0,0,0,new(),new WaveSkill(12,1),null);
        var wave=new WaveStart(1,3,false,true,[123],1,[Member(10,false),Member(20,true)]);
        Reject(reason,()=>service.PrepareDeployment(account,102));
        Reject(reason,()=>service.SimulateVictory(account,request,wave,skills,new Dictionary<int,long>{{10,hero}}));
        Assert.Empty(service.History(account,102));
        Assert.Equal(100,profiles.Read(account)!.Execution);
        Assert.Equal(3,service.Read(account).Chapters.Single(c=>c.Id==1001).Stages[0].Remaining);
    }

    [Fact]
    public void HeroSelectionRequiresServerStateAndRechecksEquippedSkillBeforeCharging()
    {
        SeedWave(true,true,reward:22);
        var config=new SqliteDatabase(path+".catalog.sqlite3");
        var gates=new FormationPolicyCatalog(config);
        var json=File.ReadAllText(path+".json").Replace("\"fields\":{",
            "\"fields\":{\"arrangement\":\"1|3,1|6,10|9,11|2,12|5,13|8\",\"max_hero\":\"6\",");
        File.WriteAllText(path+".grid.json",json);
        gates.Initialize(path+".grid.json");
        var clock=new GameClock(1000);
        var service=new CampaignService(new SqliteCampaignReader(database,clock),catalog,
            new SqliteAssetRepository(database,clock),new ConfigCatalog(path+".catalog.sqlite3"),gates);
        formation.PlaceStarter(account,1,1);
        var main=profiles.ReadRoster(account).Heroes.Single().Id;
        formation.Arrange(account,new(Guid.NewGuid(),2,gates.BattlePositions()!.Revision,[main,0,0,0,0,0]));
        Reject("level_catalog_changed",()=>service.PrepareDeployment(account,102));
        void SetLevels(string revision)
        {
            using var db=config.Open();
            using var tx=db.BeginTransaction();
            Execute(db,tx,"""
                INSERT OR IGNORE INTO catalog_revisions VALUES($r,'synthetic','test');
                INSERT OR IGNORE INTO hero_level_rules VALUES($r,$levels);
                INSERT INTO active_config VALUES('hero_exp',$r)
                    ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
                """,("$r",revision),("$levels",JsonSerializer.Serialize(PlayerCurve())));
            tx.Commit();
        }
        SetLevels(Revision);
        var plan=service.PrepareDeployment(account,102);
        Assert.Equal(Revision,plan.LevelRevision);
        Assert.Equal(new MainHeroProgress(2,22,22),plan.ProjectedVictory);
        Assert.Equal(0,profiles.Read(account)!.Exp);
        WaveFighter Member(int actor,bool enemy)=>new(actor,6,enemy,100,100,0,100,1,actor,false,
            10000,0,0,0,0,0,new(),new WaveSkill(12,1),null);
        var input=new WaveStart(1,3,false,true,[345],1,[Member(99,true),Member(40,false)]);
        var map=new Dictionary<int,long>{{40,main}};
        Reject("hero_skill_state_unverified",()=>plan.Bind(input,map));
        var state=new Dictionary<long,HeroSkillState>{{main,new(false,false,false,null,null,13,14)}};
        Reject("invalid_hero_skill_state",()=>plan.Bind(input,map,
            new Dictionary<long,HeroSkillState>{{main,new(false,false,false,null,null,null,0)}}));
        Reject("battle_skill_unverified",()=>plan.Bind(input,map,
            new Dictionary<long,HeroSkillState>{{main,new(false,false,false,null,null,null,9000)}}));
        Reject("battle_skill_type_mismatch",()=>plan.Bind(input,map,
            new Dictionary<long,HeroSkillState>{{main,new(false,false,false,null,null,null,12)}}));
        foreach (var (skill,reason) in new[]{(15,"battle_child_skill_unsupported"),(16,"battle_skill_buffs_unsupported"),
            (17,"battle_attack_unverified"),(18,"battle_target_unverified"),(19,"battle_revival_unsupported")})
            Reject(reason,()=>plan.Bind(input,map,new Dictionary<long,HeroSkillState>{
                {main,new(false,false,false,null,null,null,skill)}}));
        Reject("battle_skill_unverified",()=>plan.Bind(input with {Fighters=[
            input.Fighters[0] with {Common=new WaveSkill(9999,1)},input.Fighters[1]]},map,state));
        Reject("unsupported_wave",()=>plan.Bind(input with {MoreWaves=true},map,state));
        Reject("invalid_wave",()=>plan.Bind(input with {Fighters=[
            input.Fighters[0] with {Hp=110},input.Fighters[1]]},map,state));
        var wave=plan.Bind(input,map,state);
        input.Fighters[0].Stats[9]=100000;
        input.Seeds[0]=1;
        Assert.Equal(345u,wave.Seeds[0]);
        Assert.Empty(wave.Fighters[0].Stats);
        input.Fighters[0].Stats.Clear();
        Assert.Equal(new WaveSkill(14,1),wave.Fighters[1].Angry);
        var result=new ResolvedVictory(Guid.NewGuid(),plan.CharacterId,plan.Revision,plan.CampaignRevision,
            plan.ChapterId,plan.StageId,plan.MainSlots(),2,0,LevelRevision:plan.LevelRevision,
            DeploymentRevision:plan.DeploymentRevision);
        Reject("hero_skill_state_unverified",()=>service.SimulateVictory(account,result,wave,plan.SkillRevision,map));
        state[main]=new(false,false,true,null,null,13,14);
        Reject("hero_skills_changed",()=>service.SimulateVictory(account,result,wave,plan.SkillRevision,map,state));
        Assert.Equal(100,profiles.Read(account)!.Execution);
        Assert.Empty(service.History(account,102));
        var current=plan.Bind(input,map,state);
        Assert.Equal(new WaveSkill(13,1),current.Fighters[1].Angry);
        SetLevels(WaveHash("replacement"));
        Reject("level_catalog_changed",()=>service.SimulateVictory(account,result,current,plan.SkillRevision,map,state));
        Assert.Equal(100,profiles.Read(account)!.Execution);
        Assert.Empty(service.History(account,102));
        SetLevels(Revision);
        var receipt=service.SimulateVictory(account,result,current,plan.SkillRevision,map,state);
        Assert.Equal(95,receipt.Execution);
        Assert.Equal(plan.ProjectedVictory,receipt.Progress);
        SetLevels(WaveHash("replacement"));
        Assert.Equal(receipt,service.SimulateVictory(account,result,current,plan.SkillRevision,map));
        Assert.Equal(22,profiles.Read(account)!.Exp);
    }

    [Fact]
    public void DeploymentResolvesBothHeroesFromTheOwnersSavedCellsAndRejectsAnOutdatedWave()
    {
        SeedWave(true);
        Limits();
        var config=new SqliteDatabase(path+".catalog.sqlite3");
        var gates=new FormationPolicyCatalog(config);
        var json=File.ReadAllText(path+".json").Replace("\"fields\":{",
            "\"fields\":{\"arrangement\":\"1|3,1|6,10|9,11|2,12|5,13|8\",\"max_hero\":\"6\",");
        File.WriteAllText(path+".grid.json",json);
        gates.Initialize(path+".grid.json");
        var clock=new GameClock(1000);
        var service=new CampaignService(new SqliteCampaignReader(database,clock),catalog,
            new SqliteAssetRepository(database,clock),new ConfigCatalog(path+".catalog.sqlite3"),gates);
        formation.PlaceStarter(account,1,1);
        rewards.Grant(id,new("fixture","deployment","1"),new([],[],[new("hero",101,1,123),new("hero",102,1,124)]));
        var roster=profiles.ReadRoster(account).Heroes;
        long main=roster.Single(h=>h.IsMain).Id,ally=roster.Single(h=>h.TemplateId==101).Id;
        var board=formation.PlaceHero(account,2,ally,3);
        var configRevision=gates.BattlePositions()!.Revision;
        var initial=formation.Arrange(account,new(Guid.NewGuid(),board.Revision,configRevision,[ally,main,0,0,0,0]));
        var plan=service.PrepareDeployment(account,102);
        Assert.Equal(initial.Revision,plan.Revision);
        Assert.Equal([main,ally,0,0,0,0],plan.MainSlots());
        Assert.Equal(2,plan.Heroes.Count);
        WaveFighter Member(int actor,bool enemy)=>new(actor,8,enemy,100,100,0,100,1,actor,false,
            10000,0,0,0,0,0,new(),new WaveSkill(12,1),null);
        var wave=new WaveStart(1,3,false,true,[345],1,[Member(99,true),Member(40,false),Member(30,false)]);
        var map=new Dictionary<int,long>{{30,main},{40,ally}};
        var bound=plan.Bind(wave,map);
        Assert.Equal([99,40,30],bound.Fighters.Select(f=>f.Id));
        Assert.Equal([8,6,0],bound.Fighters.Select(f=>f.Position));
        Assert.Equal([false,false,true],bound.Fighters.Select(f=>f.Protagonist));
        Reject("formation_changed",()=>plan.Bind(wave,new Dictionary<int,long>{{30,main},{40,main}}));
        Reject("formation_changed",()=>plan.Bind(wave,new Dictionary<int,long>{{30,main},{40,roster.Single(h=>h.TemplateId==102).Id}}));
        var result=new ResolvedVictory(Guid.NewGuid(),plan.CharacterId,plan.Revision,plan.CampaignRevision,
            plan.ChapterId,plan.StageId,plan.MainSlots(),2,0,DeploymentRevision:plan.DeploymentRevision);
        var wrongMain=bound with {Fighters=bound.Fighters.Select(f=>f with {Protagonist=false}).ToArray()};
        Reject("main_hero_mismatch",()=>service.SimulateVictory(account,result,wrongMain,plan.SkillRevision,map));
        var swap=formation.Arrange(account,new(Guid.NewGuid(),plan.Revision,configRevision,[main,ally,0,0,0,0]));
        Reject("stale_profile",()=>service.SimulateVictory(account,result,bound,plan.SkillRevision,map));
        Assert.Empty(service.History(account,102));
        var current=service.PrepareDeployment(account,102);
        Assert.Equal(swap.Revision,current.Revision);
        var refreshed=current.Bind(wave,map);
        Assert.Equal([8,0,6],refreshed.Fighters.Select(f=>f.Position));
        var settled=service.SimulateVictory(account,result with {Revision=swap.Revision},refreshed,current.SkillRevision,map);
        Assert.Equal(95,settled.Execution);
        var played=service.Replay(account,result.BattleId);
        Assert.Equal(40,played.Turns[0].Actor);
        Assert.Equal(6,played.Positions.Single(p=>p.Actor==40).Cell);
        using var db=config.Open();
        using var tx=db.BeginTransaction();
        Execute(db,tx,"UPDATE main_formation_slot_rules SET min_level=88 WHERE slot=2");
        tx.Commit();
        Assert.Throws<InvalidDataException>(()=>service.PrepareDeployment(account,102));
        Assert.Throws<InvalidDataException>(()=>formation.ReadMainSlots(account));
        Assert.Equal(95,profiles.Read(account)!.Execution);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SimulatedWinArchivesOnePrivateReplayWithTheOriginalReceipt(bool mapped)
    {
        var rules=SeedWave(mapped);
        var skills=WaveHash(rules);
        var config=new SqliteDatabase(path+".catalog.sqlite3");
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
            Reject("arrangement_unverified",()=>Service().PrepareDeployment(account,102));
            var original=File.ReadAllText(path+".json");
            void Schedule(int level,int alternate=1)
            {
                File.WriteAllText(path+".grid.json",original.Replace("\"fields\":{",
                    "\"fields\":{\"arrangement\":\""+level+"|3,"+alternate+"|6,10|9,11|2,12|5,13|8\",\"max_hero\":\"6\","));
                gates.Initialize(path+".grid.json");
            }
            Schedule(1);
            Reject("battle_lineup_changed",()=>Service().PrepareDeployment(account,102));
            var receipt=formation.Arrange(account,new(Guid.NewGuid(),board.Revision,gates.BattlePositions()!.Revision,
                [hero,0,0,0,0,0]));
            request=request with {Revision=receipt.Revision};
            WaveStart Move(int position)=>start with {Fighters=[start.Fighters[0] with {Position=position},start.Fighters[1]]};
            Reject("battle_position_unmapped",()=>Run(Move(3)));
            Reject("battle_lineup_changed",()=>Run(Move(0)));
            Reject("battle_grid_unverified",()=>Service().SettleVictory(account,request,
                new([hero],0,0,2,3,false,false,0,0),"unmapped terminal"u8));
            Assert.Throws<InvalidDataException>(()=>gates.Initialize(path+".json"));
            // Simulate a lost head explicitly on this disposable fixture.
            using (var connection=config.Open())
            using (var tx=connection.BeginTransaction())
            {
                Execute(connection,tx,"DELETE FROM active_config WHERE feature='battle_positions'");
                tx.Commit();
            }
            Reject("arrangement_unverified",()=>Run(start));
            Schedule(10);
            Reject("slot_locked",()=>Run(start));
            Reject("slot_locked",()=>Service().PrepareDeployment(account,102));
            Schedule(1);
            Reject("tutorial_battle_unverified",()=>Service().PrepareDeployment(account,100001));
            Reject("stage_locked",()=>Service().PrepareDeployment(account,999));
            Reject("stage_terms_unverified",()=>Service().PrepareDeployment(other,102));
            Change("UPDATE campaign_attempts SET valid_until=1000 WHERE character_id=$id");
            Reject("stage_terms_unverified",()=>Service().PrepareDeployment(account,102));
            Change("UPDATE campaign_attempts SET valid_until=2000,passes=3 WHERE character_id=$id");
            Reject("no_attempts",()=>Service().PrepareDeployment(account,102));
            Change("""
                UPDATE campaign_attempts SET passes=0 WHERE character_id=$id;
                UPDATE wallet_balances SET balance=4 WHERE character_id=$id AND currency_id='execution';
                """);
            StageQuote ReadPrice()=>Service().Read(account).Chapters.Single(c=>c.Id==1001).Stages.Single().Quote!;
            Assert.Equal(new StageQuote(5,2,1,false,null){PlayerExp="0"},ReadPrice());
            Reject("insufficient_execution",()=>Service().PrepareDeployment(account,102));
            Change("UPDATE wallet_balances SET balance=100 WHERE character_id=$id AND currency_id='execution'");
            var plan=Service().PrepareDeployment(account,102);
            Assert.Equal(new StageQuote(5,2,1,true,null){PlayerExp="0"},ReadPrice());
            Assert.Equal(2,plan.EntryCost);
            Assert.Equal(3,plan.WinRemainder);
            Assert.Equal((id,receipt.Revision,1001,102,5,3),(plan.CharacterId,plan.Revision,plan.ChapterId,
                plan.StageId,plan.WinCost,plan.Remaining));
            Assert.Equal(skills,plan.SkillRevision);
            Assert.Equal(Revision,plan.CampaignRevision);
            Assert.Equal(request.Formation,plan.MainSlots());
            Reject("deployment_catalog_changed",()=>Run(start));
            request=request with {DeploymentRevision=plan.DeploymentRevision};
            start=plan.Bind(start,mapping);
            Schedule(1,2);
            Reject("deployment_catalog_changed",()=>Run(start));
            Schedule(1);
            var misplaced=Move(3);
            Reject("formation_changed",()=>plan.Bind(misplaced,new Dictionary<int,long>{{10,profiles.ReadRoster(other).Heroes.Single().Id}}));
            Reject("invalid_wave",()=>plan.Bind(start with {Fighters=[start.Fighters[0],start.Fighters[0]]},mapping));
            start=plan.Bind(misplaced,mapping);
            Assert.Equal(3,misplaced.Fighters[0].Position);
            Assert.Equal(6,start.Fighters[0].Position);
            Assert.True(start.Fighters[0].Protagonist);
            Assert.Equal(misplaced.Fighters[1].Id,start.Fighters[1].Id);
            Assert.NotSame(misplaced.Fighters[1].Stats,start.Fighters[1].Stats);
        }
        else
        {
            Reject("battle_grid_unverified",()=>Service().PrepareDeployment(account,102));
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
                """,("$new",WaveHash(replacement)),("$doc",replacement));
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
