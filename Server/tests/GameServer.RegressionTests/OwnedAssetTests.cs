using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Formation;
using TranKyLoanThe.GameServer.Modules.Economy;
using TranKyLoanThe.GameServer.Modules.Inventory;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Modules.Campaign;
using TranKyLoanThe.GameServer.Modules.Equipment;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

// Synthetic prices, templates, entitlements and capacities. No production seed.
public sealed partial class OwnedAssetTests
{
    private readonly string path = Path.Combine(Environment.GetEnvironmentVariable("TRANKY_TEST_ARTIFACTS")
        ?? Path.GetTempPath(), $"assets-{Guid.NewGuid():N}.sqlite3");
    private readonly string account, other;
    private readonly long id;
    private readonly SqliteDatabase database;
    private readonly EconomyStorageFixture rewards;
    private readonly ProfileStorageFixture profiles;
    private readonly AssetCatalog catalog;
    private readonly FormationService formation;
    private AssetInventory Inventory => new(new SqliteAssetRepository(database), catalog);
    private static readonly string Revision = new('b',64);

    private void ImportGate(int node,int? level,int? stage=null)
    {
        var input=path+".gate.json";
        var rule=new { id=node, require_lv=level, require_strongh_id=stage };
        File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(
            new { version="1.4.4199", function_node=new[]{rule} }));
        new ConfigCatalog(path+".catalog.sqlite3").Initialize(input);
    }

    public OwnedAssetTests()
    {
        var accounts = new SqliteAccountStore(path);
        accounts.Initialize();
        account = accounts.CreatePlayer("owner","fixture-hash").Id;
        other = accounts.CreatePlayer("second","fixture-hash").Id;
        profiles = new ProfileStorageFixture(path);
        profiles.Initialize();
        profiles.Initialize();
        id = profiles.Create(account,1,"An").Uid;
        profiles.Create(other,2,"Van");
        database = new SqliteDatabase(path);
        rewards = new EconomyStorageFixture(path);
        var config = new SqliteDatabase(path + ".catalog.sqlite3");
        catalog = new AssetCatalog(config);
        catalog.Initialize(null);
        var slots = new FormationPolicyCatalog(config);
        File.WriteAllText(path+".json","""
            {"baseline":"1.4.4199","record":1,"table":"current_config","fields":{
              "discharge_level_limit":"30","battle_number_limit":"1|1,1|2,2|3,16|4,24|5,28|6"}}
            """);
        slots.Initialize(path+".json");
        formation = new FormationService(new SqliteCharacterRepository(database),slots,new SqliteAssetRepository(database));
        using var db = config.Open();
        using var tx = db.BeginTransaction();
        Execute(db,tx,"""
            INSERT INTO catalog_revisions VALUES($r,'synthetic','test');
            INSERT INTO active_config VALUES('fragments',$r);
            INSERT INTO fragment_rules VALUES($r,50001,'hero',555,5,554),($r,50002,'hero',556,NULL,NULL),
               ($r,3113001,'equipment',113001,3,NULL),($r,10006,'item',10007,2,NULL);
            """, ("$r", Revision));
        tx.Commit();
    }

    private void Change(string sql)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction();
        Execute(db,tx,sql,("$id",id));
        tx.Commit();
    }

    private void VerifyDefaultFashion(string directory)
    {
        var db=new SqliteDatabase(path+".looks.sqlite3");
        var target=new AssetCatalog(db);
        target.Initialize(directory);
        Assert.Empty(target.DefaultAppearances());
        var input=Path.Combine(directory,"appearance.json");
        var first=new {maleTemplateId=500,femaleTemplateId=511,initialQuality=2,fashionId=7};
        var second=first with {maleTemplateId=512,femaleTemplateId=513,initialQuality=6,fashionId=9};
        void Import(params object[] pairs)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",defaultFashion=pairs}));
            target.Initialize(directory,input);
        }
        Import(second,first);
        var loaded=target.DefaultAppearances();
        Assert.Equal(4,loaded.Count);
        Assert.Equal(1,loaded[500].Sex);
        Assert.Equal(2,loaded[511].Sex);
        Assert.Equal(9,loaded[513].FashionId);
        Assert.Equal(64,loaded[513].Revision.Length);
        Import(first,second);
        Assert.Equal(loaded[513],new AssetCatalog(db).DefaultAppearances()[513]);
        Assert.Throws<InvalidDataException>(()=>Import());
        Assert.Throws<InvalidDataException>(()=>Import(first));
        Assert.Throws<InvalidDataException>(()=>Import(first,first));
        Assert.Throws<InvalidDataException>(()=>Import(first,second with {initialQuality=2}));
        Assert.Throws<InvalidDataException>(()=>Import(first,second with {fashionId=800}));
        Assert.Throws<InvalidDataException>(()=>Import(first,second with {femaleTemplateId=800}));
        Assert.Throws<InvalidDataException>(()=>Import(first,second with {femaleTemplateId=512,maleTemplateId=513}));
        Assert.Equal(loaded[513],target.DefaultAppearances()[513]);
        using var connection=db.Open();
        using var tx=connection.BeginTransaction();
        Execute(connection,tx,"UPDATE protagonist_appearance_rules SET rules_json='[]'");
        tx.Commit();
        Assert.Throws<InvalidDataException>(()=>target.DefaultAppearances());
    }

    private void Limits() => Change("INSERT INTO character_bag_limits VALUES($id,'hero',3),($id,'equipment',1)");
    private static void Reject(string error, Action action) => Assert.Equal(error,Assert.Throws<GameFault>(action).Code);

    [Fact]
    public void ImportChecksIndexedProductsAndRollsBackAllRuleGroupsTogether()
    {
        // Synthetic reference tables reproduce only the visible index shape.
        var directory=Directory.CreateDirectory(path+".reference").FullName;
        void Reference(string name, string sql)
        {
            using var db=new SqliteDatabase(Path.Combine(directory,name+".db")).Open();
            using var tx=db.BeginTransaction();
            Execute(db,tx,sql);
            tx.Commit();
        }
        Reference("hero","CREATE TABLE hero(id INTEGER); INSERT INTO hero VALUES(500),(511),(512),(513)");
        Reference("fashion","CREATE TABLE fashion(id INTEGER); INSERT INTO fashion VALUES(7),(9)");
        Reference("copy","""
            CREATE TABLE copy(id INTEGER,copy_type TEXT);
            INSERT INTO copy VALUES(1000,'1'),(1001,'1'),(1002,'1');
            CREATE TABLE strongh(id INTEGER);
            INSERT INTO strongh VALUES(101),(102),(103),(104);
            """);
        Reference("copy_small","CREATE TABLE copy_elite(id INTEGER); INSERT INTO copy_elite VALUES(2001)");
        Reference("skill","CREATE TABLE skill(id INTEGER); INSERT INTO skill VALUES(11),(12)");
        Reference("team","CREATE TABLE team(id INTEGER); INSERT INTO team VALUES(51),(52)");
        Reference("monster","""
            CREATE TABLE monster(id INTEGER); INSERT INTO monster VALUES(501),(502),(10001110101);
            CREATE TABLE monster_tmpl(id INTEGER); INSERT INTO monster_tmpl VALUES(21),(22);
            """);
        Reference("fightBaseData","""
            CREATE TABLE battle_config(id INTEGER); INSERT INTO battle_config VALUES(1);
            CREATE TABLE buffer(id INTEGER); INSERT INTO buffer VALUES(41),(42);
            CREATE TABLE target(id INTEGER); INSERT INTO target VALUES(101),(102);
            CREATE TABLE buff_condition(id INTEGER); INSERT INTO buff_condition VALUES(4),(163);
            """);
        Reference("avatar_box","CREATE TABLE avatar_box(id INTEGER); INSERT INTO avatar_box VALUES(9)");
        Reference("level_limit","CREATE TABLE level_limit(id INTEGER); INSERT INTO level_limit VALUES(1)");
        Reference("equip_lv_up","CREATE TABLE equip_lv_up(id INTEGER); INSERT INTO equip_lv_up VALUES(1)");
        Reference("level_up_exp","CREATE TABLE level_up_exp(id INTEGER); INSERT INTO level_up_exp VALUES(3)");
        Reference("hero_progress","CREATE TABLE hero_progress(id INTEGER); INSERT INTO hero_progress VALUES(701),(702)");
        Reference("affix","CREATE TABLE affix(id INTEGER); INSERT INTO affix VALUES(1),(2),(3),(4),(5),(6),(9),(11)");
        Reference("herogift","CREATE TABLE herogift(id INTEGER); INSERT INTO herogift VALUES(1001)");
        Reference("hero_union","CREATE TABLE hero_union(id INTEGER); INSERT INTO hero_union VALUES(21),(22),(23)");
        Reference("hero_interface","CREATE TABLE hero_interface(id INTEGER); INSERT INTO hero_interface VALUES(1)");
        Reference("activity","""
            CREATE TABLE activity(id INTEGER);
            INSERT INTO activity VALUES(2);
            CREATE TABLE activity_grow_up(id INTEGER);
            WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<24)
            INSERT INTO activity_grow_up SELECT i FROM n;
            """);
        Reference("bag","CREATE TABLE bag(id INTEGER); INSERT INTO bag VALUES(1),(2)");
        Reference("vip","CREATE TABLE vip(id INTEGER,vip_level TEXT); INSERT INTO vip VALUES(1000,'0')");
        Reference("raffle","CREATE TABLE raffle(id INTEGER); INSERT INTO raffle VALUES(0),(1),(2),(3),(4)");
        Reference("item_normal","""
            CREATE TABLE item_normal(id INTEGER,type TEXT);
            INSERT INTO item_normal VALUES(14336,'12'),(10010,'1'),(10012,'1'),(10014,'1'),(10015,'1');
            INSERT INTO item_normal VALUES(10201,'10'),(10202,'10'),(10203,'10'),(10204,'10');
            """);
        Reference("item","""
            CREATE TABLE item_direct(id INTEGER);
            INSERT INTO item_direct VALUES(20001),(20003);
            CREATE TABLE item_arm(id INTEGER);
            INSERT INTO item_arm VALUES(113001);
            CREATE TABLE item_soul(id INTEGER,composit_hero_id TEXT);
            WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<160)
            INSERT INTO item_soul SELECT i+50000,'500' FROM n;
            CREATE TABLE item_fragment(id INTEGER,composit_id TEXT);
            WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<52)
            INSERT INTO item_fragment SELECT i+3113000,'113001' FROM n;
            """);
        var target=new AssetCatalog(new SqliteDatabase(path+".reviewed.sqlite3"));
        VerifyDefaultFashion(directory);
        VerifyContentImport(directory);
        VerifySaleImport(directory);
        target.Initialize(directory);
        Assert.Equal(212,target.Read().Rules.Count);
        Assert.All(target.Read().Rules.Values,x=>Assert.Null(x.Required));
        var input=Path.Combine(directory,"rules.json");
        const string valid = """
            {"version":"1.4.4199","equipment":[{"templateId":113001,"type":2,"ifExp":0,"ifNotEquip":0}],
             "levels":{"playerLevelLimit":3,"factor":[10000,0,30],"itemExp":{"10010":2,"10012":4,"10014":8,"10015":16},
                       "heroCurves":{"500":1},"curves":{"1":[0,20,35]}},
             "fragments":[{"sourceId":50001,"targetId":500,"required":5,"kind":"hero","prototypeId":500},
                          {"sourceId":14336,"targetId":10012,"required":2,"kind":"item"}]}
            """;
        File.WriteAllText(input,valid);
        target.Initialize(directory,input);
        var committed=target.Read().Revision;
        VerifyRecruitmentImport(target,directory,input);
        VerifyBattleImport(target,directory,input);
        Assert.Equal(committed,target.Read().Revision);
        var campaign=new CampaignRules([
            new(1000,1,0,null,null,[new(102,3,MaxStars:3,WinCost:6,NormalPlayerReward:7,EntryCost:1,RequiredLevel:3),new(101,4)],Scores:[1,4,5]),
            new(1001,1,1,0,[1000],[new(103,3)]),
            new(2001,2,15,300,[1001],[new(104,2)])],[new(3,10010,1)]);
        void ImportCampaign(CampaignRules campaign)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",campaign}));
            target.Initialize(directory,input);
        }
        ImportCampaign(campaign with {SweepItemId=10010});
        Assert.Equal(10010,target.Campaign()!.Value.Rules.SweepItemId);
        Assert.Throws<InvalidDataException>(()=>ImportCampaign(campaign with {SweepItemId=10009}));
        Assert.Throws<InvalidDataException>(()=>ImportCampaign(campaign with {SweepItemId=0}));
        ImportCampaign(campaign);
        Assert.Null(target.Campaign()!.Value.Rules.SweepItemId);
        var saved=target.Campaign()!.Value;
        VerifyOpponentImport(target,directory,input,saved.Revision,campaign);
        Assert.Equal(102,saved.Rules.Chapters[0].Stages[0].Id);
        Assert.Equal(6,saved.Rules.Chapters[0].Stages[0].WinCost);
        Assert.Equal(1,saved.Rules.Chapters[0].Stages[0].EntryCost);
        Assert.Equal(3,saved.Rules.Chapters[0].Stages[0].RequiredLevel);
        Assert.Null(saved.Rules.Chapters[0].Stages[1].EntryCost);
        Assert.Equal(7,saved.Rules.Chapters[0].Stages[0].NormalPlayerReward);
        Assert.Equal([1,4,5],saved.Rules.Chapters[0].Scores!);
        Assert.Equal(committed,target.Read().Revision);
        foreach (var invalid in new ChapterRule[] {
            campaign.Chapters[0] with {Requires=[1001]},
            campaign.Chapters[0] with {Stages=[new(103,3)]},
            campaign.Chapters[0] with {Opens=[999]},
            campaign.Chapters[0] with {Stages=[new(101,1,[999])]},
            campaign.Chapters[0] with {Scores=[1,4,4]},
            campaign.Chapters[0] with {Scores=[2,1]},
            campaign.Chapters[0] with {Scores=[7]},
            campaign.Chapters[0] with {Scores=null,Stages=[new(102,1,MaxStars:4)]},
            campaign.Chapters[0] with {Scores=null,Stages=[new(102,1,WinCost:-1)]},
            campaign.Chapters[0] with {Scores=null,Stages=[new(102,1,EntryCost:0)]},
            campaign.Chapters[0] with {Scores=null,Stages=[new(102,1,WinCost:4,EntryCost:5)]},
            campaign.Chapters[0] with {Scores=null,Stages=[new(102,1,WinCost:4,EntryCost:-1)]},
            campaign.Chapters[0] with {Scores=null,Stages=[new(102,1,RequiredLevel:-1)]},
            campaign.Chapters[0] with {Scores=null,Stages=[new(102,1,NormalPlayerReward:-1)]},
            campaign.Chapters[0] with {Kind=2}})
            Assert.Throws<InvalidDataException>(()=>ImportCampaign(campaign with
                {Chapters=[invalid,..campaign.Chapters.Skip(1)]}));
        Assert.Equal(saved.Revision,target.Campaign()!.Value.Revision);
        File.WriteAllText(input,valid);
        Assert.Equal(5,target.Read().Rules[50001].Required);
        Assert.Equal(2,target.Equipment().Types[113001]);
        void ImportRefinement(RefinementRules rules)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",refinement=rules},
                System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        var refine=FixtureRefinement();
        var cost=refine.Payments![0];
        var ten=refine.Payments[1];
        ImportRefinement(refine);
        var checkedRevision=target.Refinement()!.Revision;
        ImportRefinement(refine with {Payments=[ten,cost]});
        Assert.Equal(checkedRevision,target.Refinement()!.Revision);
        foreach (var invalid in new[]{refine with {Payments=null},refine with {Payments=[cost,cost]},
            refine with {Payments=[ten,cost with {ItemsOnly=null}]},refine with {Payments=[ten,cost with {Level=null}]},
            refine with {Payments=[ten,cost with {Materials=new(){[10201]=4}}]},
            refine with {ItemExp=new(){[10201]=2,[10202]=5,[10203]=10,[10010]=20}},
            refine with {Arms=new(){[113001]=refine.Arms[113001] with {Gains=[[999,1]]}}},
            refine with {Arms=new(){[113001]=refine.Arms[113001] with {IfProgress=0}}},
            refine with {Arms=new(){[113001]=refine.Arms[113001] with {CurveId=99}}},
            refine with {MultiVip=99},refine with {Curves=new(){[3]=[1,0,3]}}})
            Assert.Throws<InvalidDataException>(()=>ImportRefinement(invalid));
        Assert.Equal(checkedRevision,target.Refinement()!.Revision);
        var prices=new ReinforcementRules([10000,0,10],new(){[113001]=1},new(){[1]=new(){[0]=2,[1]=4}},null);
        void ImportFees(ReinforcementRules rules)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new { version="1.4.4199",reinforcement=rules },
                System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        ImportFees(prices);
        Assert.Null(target.Reinforcement()!.Rules.Outcomes);
        var single=new ReinforcementOutcome(113001,0,"single",2);
        var multiGain=single with {Mode="multi"};
        ImportFees(prices with { Outcomes=[single,multiGain] });
        var feeRevision=target.Reinforcement()!.Revision;
        ImportFees(prices with { Outcomes=[multiGain,single] });
        Assert.Equal(feeRevision,target.Reinforcement()!.Revision);
        foreach (var bad in new[]{prices,prices with {Outcomes=[single,single]},prices with {Outcomes=[single,multiGain with {TargetLevel=3}]},
            prices with {Outcomes=[single,multiGain with {Level=null}]},prices with {TemplateCurves=new(){[999]=1}},
            prices with {TemplateCurves=new(){[113001]=7},Curves=new(){[7]=new(){[1]=1}}},
            prices with {Curves=new(){[1]=new(){[0]=0}}}})
            Assert.Throws<InvalidDataException>(()=>ImportFees(bad));
        Assert.Equal(feeRevision,target.Reinforcement()!.Revision);
        Assert.Equal(committed,target.Read().Revision);
        File.WriteAllText(input,valid.Replace("\"targetId\":500","\"targetId\":501")
            .Replace("\"type\":2","\"type\":3").Replace("[0,20,35]","[0,19,35]"));
        Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
        File.WriteAllText(input,"""{"version":"1.4.4199","fragments":[]}""");
        Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
        target.Initialize(directory);
        Assert.Equal(committed,target.Read().Revision);
        Assert.Equal(20,target.LevelRules()!.Curves[1][1]);
        Assert.Equal(2,target.Equipment().Types[113001]);
        File.WriteAllText(input,valid.Replace("[0,20,35]","[0,20]"));
        Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
        Assert.Equal(3,target.LevelRules()!.Curves[1].Length);
        var originalLevels=target.LevelRules()!;
        Assert.Equal(3,originalLevels.PlayerLevelLimit);
        var curveRevision=target.Levels()!.Revision;
        foreach (var changed in new[]{"[1,20,35]","[0,19,36]","[0,20,34,1]"})
        {
            File.WriteAllText(input,valid.Replace("[0,20,35]",changed));
            Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
            Assert.Equal(curveRevision,target.Levels()!.Revision);
        }
        foreach (var replacement in new[]{"","\"playerLevelLimit\":0,","\"playerLevelLimit\":2,"})
        {
            File.WriteAllText(input,valid.Replace("\"playerLevelLimit\":3,",replacement));
            Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
            Assert.Equal(3,target.LevelRules()!.PlayerLevelLimit);
        }
        void Costs(params LevelPayment[] costs)
        {
            var projection=new {version="1.4.4199",levels=originalLevels with {Payments=costs}};
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(projection,System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        var exact=new LevelPayment(500,1,0,"single",2,true,new(){[10010]=2,[10012]=4});
        var multi=new LevelPayment(500,1,1,"auto",3,true,new(){[10010]=27});
        Costs(exact,multi);
        var levelRevision=target.Levels()!.Revision;
        Costs(multi,exact);
        Assert.Equal(levelRevision,target.Levels()!.Revision);
        var options=exact with {AlternativeCosts=[new(){[10010]=10},new(){[10012]=5}]};
        Costs(options,multi);
        var optionsRevision=target.Levels()!.Revision;
        Assert.NotEqual(levelRevision,optionsRevision);
        Costs(multi,options with {AlternativeCosts=options.AlternativeCosts!.Reverse().ToArray()});
        Assert.NotEqual(optionsRevision,target.Levels()!.Revision);
        Costs(multi,options);
        foreach (var invalid in new SortedDictionary<int,int>[][] {
            [],[null!],[new()],[new(){[10010]=11}],[new(){[10010]=0,[10012]=5}],
            [new(){[999]=10}],[exact.ItemCost],[new(){[10010]=10},new(){[10010]=10}]})
        {
            Assert.Throws<InvalidDataException>(()=>Costs(exact with {AlternativeCosts=invalid},multi));
            Assert.Equal(optionsRevision,target.Levels()!.Revision);
        }
        Costs(exact,multi);
        Assert.Equal(levelRevision,target.Levels()!.Revision);
        Assert.Throws<InvalidDataException>(()=>Costs(exact));
        foreach (var bad in new[] {exact with {ItemCost=new(){[10010]=11}},exact with {ItemsOnly=null},
            exact with {ItemCost=new(){[12345]=10}},exact with {CurrentExp=null},exact with {Mode="invalid"},
            exact with {Level=0},exact with {TargetLevel=3},exact with {TargetLevel=100},exact with {TemplateId=42}})
            Assert.Throws<InvalidDataException>(()=>Costs(bad,multi));
        Assert.Throws<InvalidDataException>(()=>Costs(exact,multi,exact));
        Assert.Equal(levelRevision,target.Levels()!.Revision);
        var carry=exact with {ItemCost=new(){[10010]=11},GrantedExp=22};
        Costs(carry,multi);
        var revised=target.Levels()!;
        Assert.NotEqual(levelRevision,revised.Revision);
        Assert.Equal(22,Assert.Single(revised.Rules.Payments!,p=>p.Mode=="single").GrantedExp);
        foreach (var bad in new[] {carry with {GrantedExp=20},carry with {GrantedExp=null},
            carry with {GrantedExp=18,ItemCost=new(){[10010]=9}},
            carry with {GrantedExp=56,ItemCost=new(){[10010]=28}},
            carry with {GrantedExp=long.MaxValue}})
            Assert.Throws<InvalidDataException>(()=>Costs(bad,multi));
        Assert.Equal(revised.Revision,target.Levels()!.Revision);
        Costs(exact,multi);
        Assert.Equal(levelRevision,target.Levels()!.Revision);
        const string bags = """
            {"version":"1.4.4199","bags":{"vipLevel":0,"vipId":1000,"rules":[
              {"id":1,"base":10,"vipBonus":3,"step":2,"limit":3,"prices":[{"until":1,"gold":2},{"until":3,"gold":4}]},
              {"id":2,"base":7,"vipBonus":0,"step":5,"limit":1,"prices":[{"until":1,"gold":9}]}]}}
            """;
        File.WriteAllText(input,bags);
        target.Initialize(directory,input);
        Assert.Equal(committed,target.Read().Revision);
        var policy=target.Bags()!;
        Assert.Equal(13,policy.Rules[0].Capacity(0));
        Assert.Equal(4,policy.Rules[0].Price(1));
        Assert.Null(policy.Rules[0].Price(3));
        foreach (var invalid in new[]{bags.Replace("1000","1001"),bags.Replace("\"until\":3","\"until\":2"),
            bags.Replace("\"step\":2","\"step\":2147483647"),bags.Replace("\"gold\":4","\"gold\":-1")})
        {
            File.WriteAllText(input,invalid);
            Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
            Assert.Equal(policy.Revision,target.Bags()!.Revision);
        }
        // A Dev reader may have all arm recipes but no accessible hero or item fields.
        string Family(string[] groups, int count) => System.Text.Json.JsonSerializer.Serialize(new {
            version="1.4.4199", fragmentGroups=groups,
            fragments=Enumerable.Range(1,count).Select(i=>new {
                kind="equipment", sourceId=3113000+i, targetId=113001, required=i+1
            })
        });
        var gearRecipes=Family(["equipment"],52);
        File.WriteAllText(input,gearRecipes.Replace("\"required\":","\"initialLevel\":-1,\"required\":"));
        Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
        File.WriteAllText(input,gearRecipes.Replace("\"required\":","\"initialLevel\":0,\"required\":"));
        target.Initialize(directory,input);
        var merged=target.Read();
        Assert.Equal(0,merged.Rules[3113001].InitialLevel);
        File.WriteAllText(input,gearRecipes);
        Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
        Assert.Equal(merged.Revision,target.Read().Revision);
        Assert.NotEqual(committed,merged.Revision);
        Assert.Equal(5,merged.Rules[50001].Required);
        Assert.Equal(500,merged.Rules[50001].PrototypeId);
        Assert.Equal(2,merged.Rules[14336].Required);
        Assert.Equal(52,merged.Rules.Values.Count(r=>r.Kind=="equipment" && r.Required!=null));
        var tiers=Enumerable.Range(1,24).Select(i=>new GrowthTier(i,1,i,
            [new(4,50001,5),new(4,113001,1,InitialLevel:3),new(5,500,1,500)],null)).ToArray();
        void Project(GrowthTier[] rows,ActivityFrame[]? frames=null)
        {
            var data=new {version="1.4.4199",growth=new GrowthRules(4,"",rows,frames)};
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(data,System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        Project(tiers);
        var growth=target.Growth()!.Value;
        Assert.Equal("equipment",growth.Catalog.Items[113001]);
        Assert.Equal(3,growth.Catalog.Rules.Rows[0].Reward[1].InitialLevel);
        var wrong=tiers.ToArray();
        wrong[0]=wrong[0] with {Reward=[new(4,50001,1,InitialLevel:1)]};
        Assert.Throws<InvalidDataException>(()=>Project(wrong));
        wrong[0]=wrong[0] with {Reward=[new(4,113001,1,InitialLevel:-1)]};
        Assert.Throws<InvalidDataException>(()=>Project(wrong));
        wrong[0]=wrong[0] with {Reward=[new(4,113001,1)]};
        Assert.Throws<InvalidDataException>(()=>Project(wrong));
        Assert.Equal("item",growth.Catalog.Items[50001]);
        Assert.Equal(merged.Revision,target.Read().Revision);
        Assert.Throws<InvalidDataException>(()=>Project(tiers[..23]));
        tiers[2]=tiers[2] with { Level=1 };
        Assert.Throws<InvalidDataException>(()=>Project(tiers));
        tiers[2]=tiers[2] with { Level=3,Reward=[new(5,888888,1,500)] };
        Assert.Throws<InvalidDataException>(()=>Project(tiers));
        Assert.Equal(growth.Revision,target.Growth()!.Value.Revision);
        var withFrame=growth.Catalog.Rules.Rows.ToArray();
        withFrame[2]=withFrame[2] with { Reward=[new(35,9,1)] };
        ActivityFrame frame=new(9,3,[new(4,10010,2),new(1,0,3)]);
        Project(withFrame,[frame]);
        var reviewed=target.Growth()!.Value;
        Assert.Equal("item",reviewed.Catalog.Items[10010]);
        Assert.Throws<InvalidDataException>(()=>Project(withFrame));
        Assert.Throws<InvalidDataException>(()=>Project(withFrame,[frame with {FrameClass=1}]));
        Assert.Throws<InvalidDataException>(()=>Project(withFrame,[frame with {Recycle=[new(35,9,1)]}]));
        Assert.Throws<InvalidDataException>(()=>Project(withFrame,[frame with {Recycle=[new(4,10011,1)]}]));
        Assert.Throws<InvalidDataException>(()=>Project(withFrame,[frame,frame]));
        withFrame[2]=withFrame[2] with { Reward=[new(35,10,1)] };
        Assert.Throws<InvalidDataException>(()=>Project(withFrame,[frame with {Id=10}]));
        Assert.Equal(reviewed.Revision,target.Growth()!.Value.Revision);
        var timedTiers=reviewed.Catalog.Rules.Rows.ToArray();
        timedTiers[0]=timedTiers[0] with {Reward=[new(4,10010,1,ExpireTime:100L)]};
        Assert.Throws<InvalidDataException>(()=>Project(timedTiers,[frame]));
        timedTiers[0]=timedTiers[0] with {Reward=[new(4,20001,1,ExpireTime:0L)]};
        Assert.Throws<InvalidDataException>(()=>Project(timedTiers,[frame]));
        timedTiers[0]=timedTiers[0] with {Reward=[new(4,20001,1,ExpireTime:2000000000L)]};
        Project(timedTiers,[frame]);
        var expiryPolicy=target.Growth()!.Value;
        timedTiers[0]=timedTiers[0] with {Reward=[new(4,20001,1)]};
        Assert.Throws<InvalidDataException>(()=>Project(timedTiers,[frame]));
        Assert.Equal(expiryPolicy.Revision,target.Growth()!.Value.Revision);
        void ImportUse(params DirectUseRule[] directUse)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",directUse},
                System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        DirectUseRule direct=new(20001,1,10,false,"fixedUnrestricted",[new(2,0,2),new(4,10010,3)]);
        ImportUse(direct);
        var activeUse=target.DirectUse()!.Value.Revision;
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct,direct));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {TemplateId=20002}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {Mode="random"}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {LimitUse=null}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {Rewards=[new(4,20001,1)]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {MaximumLevelExclusive=1}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {DailyLimit=2}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {LimitUse=true,DailyLimit=0}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {DelayDays=-1}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {Rewards=[new(2,0,1,ExpireTime:123)]}));
        Assert.Equal(activeUse,target.DirectUse()!.Value.Revision);
        void ImportBatch(DirectUseRule rule,int limit,params int[] templateIds)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new
                {version="1.4.4199",directUse=new[]{rule},oneClickBoxes=new {limit,templateIds}},
                System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        ImportBatch(direct,2,20001);
        var batch=target.DirectUseWithBoxes()!.Value;
        Assert.NotEqual(activeUse,batch.Revision);
        Assert.Equal(2,batch.Boxes!.Limit);
        Assert.Throws<InvalidDataException>(()=>ImportBatch(direct,0,20001));
        Assert.Throws<InvalidDataException>(()=>ImportBatch(direct,2,20001,20001));
        Assert.Throws<InvalidDataException>(()=>ImportBatch(direct,2,20002));
        Assert.Throws<InvalidDataException>(()=>ImportBatch(direct with {LimitUse=true},1,20001));
        Assert.Throws<InvalidDataException>(()=>ImportBatch(direct with {DelayDays=1},1,20001));
        Assert.Equal(batch.Revision,target.DirectUse()!.Value.Revision);
        ImportUse(direct);
        Assert.Null(target.DirectUseWithBoxes()!.Value.Boxes);
        Assert.Equal(activeUse,target.DirectUse()!.Value.Revision);
        DirectUseRule choice=new(20001,1,10,null,"choice",
            [new(4,50001,5),new(4,113001,1,InitialLevel:3),new(5,500,1,500),new(2,0,7)],8,2);
        ImportUse(choice);
        var offered=target.DirectUse()!.Value;
        Assert.Equal(choice.Rewards,offered.Rules[20001].Rewards);
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {BagInputLimit=null}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {SelectMaxNum=0}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {LimitUse=true}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {UseBagIds=[1,3]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {UseBagIds=[2,2]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {Rewards=[new(4,113002,1)]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {Rewards=[new(4,50001,1,InitialLevel:2)]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {Rewards=[new(5,500,1)]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {Rewards=[new(4,20001,1)]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {Rewards=[new(35,9,1)]}));
        Assert.Equal(offered.Revision,target.DirectUse()!.Value.Revision);
        ImportUse(choice with {Rewards=choice.Rewards.Reverse().ToArray()});
        Assert.NotEqual(offered.Revision,target.DirectUse()!.Value.Revision);
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {DailyLimit=1}));
        var nested=choice with { TemplateId=20003, Rewards=[new(4,20001,1)] };
        Assert.Throws<InvalidDataException>(()=>ImportUse(nested));
        Assert.Throws<InvalidDataException>(()=>ImportUse(nested,direct with {Rewards=[new(4,20003,1)]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(choice with {CampaignChapters=[3]}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {CampaignChapters=[3],DelayDays=1}));
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct with {CampaignChapters=[3,3]}));
        var fixedMixed=direct with {CampaignChapters=[3],Rewards=[new(5,500,1,500),
            new(4,113001,1,InitialLevel:3),new(4,50001,1)]};
        ImportUse(nested,fixedMixed);
        Assert.Equal(fixedMixed.Rewards,target.DirectUse()!.Value.Rules[20001].Rewards);
        ImportUse(direct with {LimitUse=true,DailyLimit=2,DelayDays=1});
        var timed=target.DirectUse()!.Value;
        Assert.Equal(2,timed.Rules[20001].DailyLimit);
        Assert.Throws<InvalidDataException>(()=>ImportUse(direct));
        Assert.Equal(timed.Revision,target.DirectUse()!.Value.Revision);
        void EvolveProjection(params EvolutionRule[] rules)
        {
            var data=new {version="1.4.4199",evolution=rules};
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(data,System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        var one=new EvolutionRule(500,1,701,1,10,new(10010,2),null,null,null,500,false,false);
        var two=one with {Step=2,RuleId=702};
        EvolveProjection(two,one);
        var evolution=target.Evolution()!;
        Assert.Equal(one,evolution.Rules[(500,1)]);
        var factors=new HeroFactors(500,[1,4,5,9],new(){[1]=100},null,null,null,
            new(){[1]=new(1001,[[1,5]])});
        var attributePolicy=new AttributeRules([2,3,6],new(){[1]=2},new(){[500]=factors},
            new(){[113001]=new(new(){[4]=20},null)});
        void Import(AttributeRules attributes)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",attributes},
                System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        Import(attributePolicy);
        var stamp=target.Attributes()!.Revision;
        var inventory=new AssetInventory(new SqliteAssetRepository(database),target);
        Change("INSERT INTO equipment_instances(character_id,template_id) VALUES($id,113001)");
        Assert.Null(Assert.Single(inventory.Read(account).Equipment).BaseAttributes);
        Change("UPDATE equipment_instances SET level=0 WHERE character_id=$id");
        Assert.Equal(20,Assert.Single(inventory.Read(account).Equipment).BaseAttributes![4]);
        Assert.Empty(inventory.Read(other).Equipment);
        foreach (var invalid in new[]{attributePolicy with {Arms=null},attributePolicy with {Tri=[2,3,999]},
            attributePolicy with {Weights=new(){[99]=1}},attributePolicy with {Heroes=new(){[501]=factors}},
            attributePolicy with {Heroes=new(){[500]=factors with {PrototypeId=501}}},
            attributePolicy with {Heroes=new(){[500]=factors with {Gifts=new(){[1]=new(123,[[1,5]])}}}}})
            Assert.Throws<InvalidDataException>(()=>Import(invalid));
        Assert.Equal(stamp,target.Attributes()!.Revision);
        AttributeRules WithArmGift(int threshold, GiftEffect effect) => attributePolicy with
        {
            Arms=new(){[113001]=attributePolicy.Arms![113001] with {StrengthGifts=new(){[threshold]=effect}}}
        };
        Import(WithArmGift(3,new(1001,[[4,2],[4,3]])));
        var gifted=target.Attributes()!;
        Assert.NotEqual(stamp,gifted.Revision);
        Assert.Equal(2,gifted.Rules.Arms![113001].StrengthGifts![3].Additions!.Length);
        foreach (var bad in new[]{attributePolicy,WithArmGift(-1,new(1001,[[4,1]])),WithArmGift(3,new(1001,null)),
            WithArmGift(3,new(1001,[[999,2]])),WithArmGift(3,new(999,[[4,1]]))})
            Assert.Throws<InvalidDataException>(()=>Import(bad));
        Assert.Equal(gifted.Revision,target.Attributes()!.Revision);
        var bonded=gifted.Rules with
        {
            Heroes=new(){[500]=factors with {UnionIds=[22,21]}},
            Unions=new(){[21]=new(2,[113001],[[1,2],[1,3]]),[22]=new(1,[500],[[4,5]])}
        };
        Import(bonded);
        var bondRevision=target.Attributes()!.Revision;
        Assert.NotEqual(gifted.Revision,bondRevision);
        Assert.Equal(2,target.Attributes()!.Rules.Unions!.Count);
        foreach (var bad in new UnionRule[]{
            new(2,[999999],[[1,3]]),new(2,[113001],[[88,3]]),new(3,[113001],[[1,3]]),
            new(4,[500],[[1,3]],500,2),new(4,[500],[[1,3]],999,1),new(1,[500,500],[[1,3]])})
            Assert.Throws<InvalidDataException>(()=>Import(bonded with
                {Unions=new(){[21]=bad,[22]=bonded.Unions![22]}}));
        Assert.Throws<InvalidDataException>(()=>Import(gifted.Rules));
        Assert.Throws<InvalidDataException>(()=>Import(bonded with {Unions=null}));
        Assert.Equal(bondRevision,target.Attributes()!.Revision);
        EvolveProjection(one,two);
        Assert.Equal(evolution.Revision,target.Evolution()!.Revision);
        Assert.Throws<InvalidDataException>(()=>EvolveProjection(one));
        foreach (var bad in new[]{one with {Copper=null},one with {AdvancedGate=null},one with {Item=new(10011,1)},
            one with {Hero=new(99999,1)},one with {RuleId=777},one with {NewTemplateId=500,NewPrototypeId=501},
            one with {Extra=one.Item},two})
            Assert.Throws<InvalidDataException>(()=>EvolveProjection(bad,two));
        Assert.Equal(evolution.Revision,target.Evolution()!.Revision);
        foreach (var invalid in new[]{ Family(["equipment"],51),Family(["hero"],52),
                    Family(["equipment","equipment"],52),Family(["equipment","hero"],52),Family([],52) })
        {
            File.WriteAllText(input,invalid);
            Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
            Assert.Equal(merged.Revision,target.Read().Revision);
        }
    }

    [Fact]
    public async Task ChoiceIndexBindsOrderedRewardToOwnedBoxAndCapacity()
    {
        var bag=new ItemBag(new SqliteInventoryReader(database),catalog);
        rewards.Grant(id,new("test","choice","1"),new([],[new(20001,8),new(20002,2)]));
        DirectUseRule choice=new(20001,1,null,null,"choice",
            [new(4,50001,5),new(4,113001,1,InitialLevel:3),new(5,555,1,554),new(2,0,7)],5,2);
        Assert.Equal(5,(choice with {SelectMaxNum=null}).Limit(1,10));
        Assert.Equal(1,choice.Limit(1,1));
        DirectUseRule[] rules=[choice,new(20002,1,null,false,"fixedUnrestricted",[new(1,0,5)],UseBagIds:[2])];
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO direct_use_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('direct_use',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        var view=bag.Read(account);
        Assert.Equal(2,view.Items[0].UseMax);
        Assert.Equal(choice.Rewards,view.Items[0].Choices);
        Assert.Null(view.Items[1].Choices);
        Assert.Equal("capacity_unverified",view.Items[1].UseBlock);
        Assert.Equal(0,view.Items[1].UseMax);
        UseDirectItem request=new(20001,2,view.Revision,Revision,Guid.NewGuid(),0);
        Reject("invalid_choice",()=>Inventory.Use(account,request with {ChoiceIndex=null}));
        Reject("invalid_choice",()=>Inventory.Use(account,request with {ChoiceIndex=-1}));
        Reject("invalid_choice",()=>Inventory.Use(account,request with {ChoiceIndex=4}));
        Reject("invalid_choice",()=>Inventory.Use(account,request with {TemplateId=20002}));
        Reject("item_limit",()=>Inventory.Use(other,request with {Revision=bag.Read(other).Revision}));
        Reject("direct_use_locked",()=>Inventory.Use(account,request with {Count=3}));
        Reject("capacity_unverified",()=>Inventory.Use(account,request with {ChoiceIndex=1}));
        Limits();
        Assert.Null(bag.Read(account).Items[1].UseBlock);
        Assert.Equal(2,bag.Read(account).Items[1].UseMax);
        Reject("bag_full",()=>Inventory.Use(account,request with {ChoiceIndex=1}));
        Assert.Equal(8,bag.Read(account).Items[0].Quantity);
        var posted=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Inventory.Use(account,request))));
        Assert.All(posted,r=>Assert.Equal(6,r.Remaining));
        Reject("request_conflict",()=>Inventory.Use(account,request with {ChoiceIndex=3}));
        Assert.Equal(10,rewards.Inventory(account).Items.Single(i=>i.TemplateId==50001).Quantity);
        var arm=request with {RequestId=Guid.NewGuid(),Revision=posted[0].Revision,ChoiceIndex=1,Count=1};
        var equipped=Inventory.Use(account,arm);
        Assert.Equal("bag_full",bag.Read(account).Items.Single(i=>i.TemplateId==20002).UseBlock);
        Assert.Equal(0,bag.Read(account).Items.Single(i=>i.TemplateId==20002).UseMax);
        Reject("bag_full",()=>Inventory.Use(account,new(20002,1,equipped.Revision,Revision,Guid.NewGuid())));
        Assert.Equal(3,Assert.Single(Inventory.Read(account).Equipment).Level);
        var hero=request with {RequestId=Guid.NewGuid(),Revision=equipped.Revision,ChoiceIndex=2};
        var roster=Inventory.Use(account,hero);
        Assert.Equal(2,profiles.ReadRoster(account).Heroes.Count(h=>h.PrototypeId==554));
        Assert.Single(profiles.ReadRoster(other).Heroes);
        Reject("bag_full",()=>Inventory.Use(account,hero with {RequestId=Guid.NewGuid(),Revision=roster.Revision}));
        var gold=request with {RequestId=Guid.NewGuid(),Revision=roster.Revision,ChoiceIndex=3};
        Assert.Equal(1,Inventory.Use(account,gold).Remaining);
        Assert.Equal(14,profiles.Read(account)!.Gold);
        Assert.Equal(1,bag.Read(account).Items.Single(i=>i.TemplateId==20001).UseMax);
        Assert.Equal(roster,Inventory.Use(account,hero));
        Assert.Equal(3,profiles.ReadRoster(account).Heroes.Count);
    }

    private sealed class GameClock(long seconds) : TimeProvider
    {
        public long Now=seconds;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Now);
    }

    [Fact]
    public void CompositionBindsDelayedProductToAcquisitionAndRecipeRevision()
    {
        var clock=new GameClock(20000L*86400-28801);
        var api=new AssetInventory(new SqliteAssetRepository(database,clock),catalog);
        var bag=new ItemBag(new SqliteInventoryReader(database,clock),catalog);
        DirectUseRule[] rules=[new(20001,1,null,false,"fixedUnrestricted",[new(2,0,3)],DelayDays:1)];
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                UPDATE fragment_rules SET target_id=20001 WHERE source_id=10006;
                INSERT INTO direct_use_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('direct_use',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        rewards.Grant(id,new("test","pieces","1"),new([], [new(10006,4)]));
        var quote=api.Read(account);
        Assert.NotEqual(Revision,quote.ConfigRevision);
        ComposeFragments request=new(10006,2,quote.Revision,quote.ConfigRevision,Guid.NewGuid());
        Reject("catalog_changed",()=>api.Compose(account,request with {ConfigRevision=Revision}));
        var product=api.Compose(account,request);
        long lot=Assert.Single(product.InstanceIds);
        Assert.Equal(lot,Assert.Single(api.Compose(account,request).InstanceIds));
        var held=Assert.Single(bag.Read(account).Items);
        Assert.Equal(lot,held.LotId);
        Assert.Equal(clock.Now,held.AcquiredAt);
        Assert.Equal("item_delayed",held.UseBlock);
        UseDirectItem use=new(20001,2,product.Revision,Revision,Guid.NewGuid(),LotId:lot);
        Reject("item_delayed",()=>api.Use(account,use));
        clock.Now++;
        Assert.Equal(0,api.Use(account,use).Remaining);
        Assert.Empty(bag.Read(account).Items);
        Assert.Equal(6,profiles.Read(account)!.Gold);
    }

    [Fact]
    public async Task TimedLotsShareDailyQuotaWithoutSharingOwnershipOrExpiry()
    {
        long midnight=20000L*86400-28800;
        var clock=new GameClock(midnight-1);
        var settlement=new RewardSettlement(new SqliteRewardRepository(database,clock));
        var bag=new ItemBag(new SqliteInventoryReader(database,clock),catalog);
        var api=new AssetInventory(new SqliteAssetRepository(database,clock),catalog);
        DirectUseRule[] rules=[new(20001,1,null,true,"fixedUnrestricted",[new(2,0,2),new(4,10010,1)],
            DailyLimit:1,DelayDays:1)];
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO direct_use_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('direct_use',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        RewardBundle expiring=new([], [new(20001,2,ExpireTime:midnight)]);
        RewardOrigin origin=new("test","lot","1");
        Assert.True(settlement.Grant(id,origin,expiring));
        Assert.False(settlement.Grant(id,origin,expiring));
        Assert.True(settlement.Grant(id,origin with {Period="2"},new([], [new(20001,1,TrackAcquisition:true)])));
        Assert.Throws<ArgumentException>(()=>settlement.Grant(id,origin,new([], [new(20001,2,AcquiredAt:1)])));
        Reject("item_expired",()=>settlement.Grant(id,origin with {Period="3"},
            new([new("gold",15)], [new(20001,1,ExpireTime:midnight-2)])));
        rewards.Grant(id,new("test","legacy","1"),new([], [new(20001,4)]));
        var before=bag.Read(account);
        var lots=before.Items.Where(i=>i.LotId!=null).ToArray();
        Assert.Equal(2,lots.Length);
        Assert.All(lots,i=>{Assert.Equal("item_delayed",i.UseBlock);Assert.Equal(midnight,i.UnlockAt);});
        Assert.Equal("item_time_unverified",before.Items.Single(i=>i.LotId==null).UseBlock);
        UseDirectItem use=new(20001,1,before.Revision,Revision,Guid.NewGuid(),LotId:lots[0].LotId);
        Reject("item_time_unverified",()=>api.Use(account,use with {LotId=null}));
        Reject("invalid_direct_use",()=>api.Use(account,use with {LotId=0}));
        Reject("item_limit",()=>api.Use(other,use with {Revision=bag.Read(other).Revision}));
        Reject("item_delayed",()=>api.Use(account,use));
        clock.Now=midnight;
        Assert.Equal(1,bag.Read(account).Items.Single(i=>i.LotId==use.LotId).UseMax);
        Change("INSERT INTO inventory_stacks VALUES($id,10010,9223372036854775807)");
        Reject("balance_limit",()=>api.Use(account,use));
        Assert.Equal(0,profiles.Read(account)!.Gold);
        Assert.Equal(1,bag.Read(account).Items.Single(i=>i.LotId==use.LotId).DailyRemaining);
        Change("UPDATE inventory_stacks SET quantity=1 WHERE character_id=$id AND item_template_id=10010");
        var attempts=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=> {
            var op=use with {RequestId=Guid.NewGuid()};
            try { api.Use(account,op); return op; }
            catch (GameFault e) when (e.Code=="stale_profile") { return null; }
        })));
        var accepted=Assert.Single(attempts,a=>a!=null)!;
        var next=use with {Revision=use.Revision+1,LotId=lots[1].LotId};
        Reject("item_daily_limit",()=>api.Use(account,next));
        Assert.All(bag.Read(account).Items.Where(i=>i.LotId!=null),i=>{
            Assert.Equal(0,i.DailyRemaining);
            Assert.Equal(0,i.UseMax);
            Assert.Equal("item_daily_limit",i.UseBlock);
        });
        clock.Now++;
        Reject("item_expired",()=>api.Use(account,next with {LotId=use.LotId}));
        clock.Now=midnight+86400;
        profiles.Initialize();
        Assert.Equal(1,api.Use(account,accepted).Remaining);
        Assert.Equal(0,api.Use(account,next).Remaining);
        Assert.Equal(4,profiles.Read(account)!.Gold);
        Assert.Single(bag.Read(account).Items,i=>i.LotId!=null);
        Assert.Equal(4,bag.Read(account).Items.Single(i=>i.TemplateId==20001 && i.LotId==null).Quantity);
        using var conn=database.Open();
        using var check=Command(conn,null,"SELECT COUNT(DISTINCT game_day) FROM item_daily_uses");
        Assert.Equal(2L,check.ExecuteScalar());
        using var fk=Command(conn,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
    }

    [Fact]
    public async Task DirectUseChargesOwnedStacksOnceAndRollsBackOnOverflow()
    {
        var bag=new ItemBag(new SqliteInventoryReader(database),catalog);
        rewards.Grant(id,new("test","direct","1"),new([], [new(20001,4),new(20002,2)]));
        var view=bag.Read(account);
        Assert.Null(view.UseRevision);
        UseDirectItem request=new(20001,3,view.Revision,Revision,Guid.NewGuid());
        Reject("direct_use_unverified",()=>Inventory.Use(account,request));
        DirectUseRule[] rules=[new(20001,2,5,false,"fixedUnrestricted",[new(2,0,2),new(4,10010,3)]),
            new(20002,1,null,true,"fixedUnrestricted",[new(1,0,1)])];
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO direct_use_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('direct_use',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        Assert.Equal(0,bag.Read(account).Items[0].UseMax);
        Reject("direct_use_locked",()=>Inventory.Use(account,request));
        Reject("direct_use_locked",()=>Inventory.Use(account,request with {TemplateId=20002,Count=2}));
        Reject("item_limit",()=>Inventory.Use(other,request with {Revision=bag.Read(other).Revision}));
        Change("UPDATE characters SET level=5 WHERE id=$id");
        Reject("direct_use_locked",()=>Inventory.Use(account,request));
        Change("UPDATE characters SET level=2 WHERE id=$id");
        Assert.Equal(4,bag.Read(account).Items[0].UseMax);
        Reject("catalog_changed",()=>Inventory.Use(account,request with {ConfigRevision=new('a',64)}));
        Reject("invalid_direct_use",()=>Inventory.Use(account,request with {Count=0}));
        Reject("item_limit",()=>Inventory.Use(account,request with {Count=5}));
        Change("INSERT INTO inventory_stacks VALUES($id,10010,9223372036854775807)");
        Reject("balance_limit",()=>Inventory.Use(account,request));
        Assert.Equal(4,bag.Read(account).Items.Single(i=>i.TemplateId==20001).Quantity);
        Assert.Equal(0,profiles.Read(account)!.Gold);
        Change("UPDATE inventory_stacks SET quantity=1 WHERE character_id=$id AND item_template_id=10010");
        var results=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Inventory.Use(account,request))));
        Assert.All(results,r=>Assert.Equal(new DirectUseResult(view.Revision+1,20001,3,1),r));
        Assert.Equal(6,profiles.Read(account)!.Gold);
        Assert.Equal(10,bag.Read(account).Items.Single(i=>i.TemplateId==10010).Quantity);
        Reject("request_conflict",()=>Inventory.Use(account,request with {Count=1}));
        Reject("stale_profile",()=>Inventory.Use(account,request with {RequestId=Guid.NewGuid()}));
        var last=request with {Count=1,Revision=view.Revision+1,RequestId=Guid.NewGuid()};
        Assert.Equal(0,Inventory.Use(account,last).Remaining);
        Assert.DoesNotContain(bag.Read(account).Items,i=>i.TemplateId==20001);
        Assert.Equal(8,profiles.Read(account)!.Gold);
        using var conn=database.Open();
        using var check=Command(conn,null,"SELECT COUNT(*) FROM economy_entries WHERE source_kind='direct_use'");
        Assert.Equal(4L,check.ExecuteScalar());
    }

    [Fact]
    public async Task ActivityFrameResolvesOwnershipAndRecyclesExactlyOnce()
    {
        var repo=new SqliteRewardRepository(database);
        var service=new GrowthRewards(catalog,new ConfigCatalog(path+".catalog.sqlite3"),repo,new RewardSettlement(repo),null);
        var rules=new GrowthCatalog(new(4,"",[
            new(1,1,1,[new(35,9,1),new(35,10,1)],null),
            new(2,1,2,[new(35,9,1),new(2,0,3),new(4,50001,1)],null),
            new(3,1,3,[new(35,10,1),new(2,0,99)],null),
            new(4,1,4,[new(35,11,1)],null),
            new(5,1,5,[new(995,9,1)],null)],
            [new(9,3,[new(2,0,4),new(4,50001,2)]),new(10,3,null)]),new(){{50001,"item"}});
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO growth_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('growth',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        ImportGate(4,1);
        Change("UPDATE characters SET level=5 WHERE id=$id");
        var view=service.Read(account);
        ClaimGrowth first=new(1,view.Revision,view.ConfigRevision);
        Assert.True(view.Entries[0].CanClaim);
        Assert.False(view.Entries[3].Supported);
        Assert.False(view.Entries[4].Supported);
        var granted=service.Claim(account,first);
        Assert.Equal([9,10],profiles.Read(account)!.OwnedFrames);
        Assert.Empty(profiles.Read(other)!.OwnedFrames);
        var selected=new SqliteCharacterRepository(database).SetHeadFrame(account,9,granted.Revision);
        Reject("stale_profile",()=>service.Claim(account,first with {Level=2,Revision=granted.Revision}));
        var current=service.Read(account);
        Assert.Equal([7,3],current.Entries.Single(x=>x.Level==2).Reward.Select(p=>p.Amount));
        Reject("growth_reward_unsupported",()=>service.Claim(account,first with {Level=3,Revision=selected.Revision}));
        Assert.Equal(0,profiles.Read(account)!.Gold);
        async Task<string> Claim()=>await Task.Run(()=>
        {
            try { service.Claim(account,first with {Level=2,Revision=selected.Revision}); return "ok"; }
            catch (GameFault e) { return e.Code; }
        });
        var attempts=await Task.WhenAll(Claim(),Claim());
        Assert.Single(attempts,x=>x=="ok");
        Assert.Single(attempts,x=>x is "already_claimed" or "stale_profile");
        var fresh=new ProfileStorageFixture(path).Read(account)!;
        Assert.Equal(9,fresh.HeadFrame);
        Assert.Equal([9,10],fresh.OwnedFrames);
        Assert.Equal(7,fresh.Gold);
        Assert.Equal(3,Assert.Single(rewards.Inventory(account).Items).Quantity);
        Assert.Equal([1,2],repo.GrowthState(account).Claimed.Order());
        Assert.True(service.Read(other).Entries[0].CanClaim);
    }

    [Fact]
    public async Task GrowthUsesStrictServerCutoffLevelAndAtomicSingleClaim()
    {
        const string cutoff="20260501000000";
        var unlocks=new ConfigCatalog(path+".catalog.sqlite3");
        var repo=new SqliteRewardRepository(database);
        GrowthRewards Service(string? opened)=>new(catalog,unlocks,repo,new RewardSettlement(repo),opened);
        Reject("growth_unverified",()=>Service(null).Read(account));
        GrowthPrize[] bundle=[new(2,0,5),new(4,50001,4),new(4,113001,1,InitialLevel:3),new(5,555,1,554)];
        GrowthTier[] rows=[new(1,1,2,[new(1,0,7)],bundle),new(2,1,3,bundle,[new(2,0,4),new(99,0,1)]),
            new(3,9,4,bundle,bundle),new(4,1,5,bundle,[new(1,0,10)])];
        var rules=new GrowthCatalog(new(4,cutoff,rows),new(){{50001,"item"},{113001,"equipment"}});
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO growth_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('growth',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        ImportGate(4,2);
        Reject("growth_locked",()=>Service(null).Read(account));
        var service=Service("20260501000001");
        Reject("growth_locked",()=>service.Read(account));
        Change("UPDATE characters SET level=5 WHERE id=$id");
        var equal=Service(cutoff).Read(account);
        Assert.Equal(7,equal.Entries[0].Reward.Single().Amount);
        var view=service.Read(account);
        Assert.NotEqual(view.ConfigRevision,equal.ConfigRevision);
        Assert.Equal(3,view.Entries.Count);
        Assert.False(view.Entries[1].Supported);
        ClaimGrowth request=new(2,view.Revision,view.ConfigRevision);
        Reject("catalog_changed",()=>service.Claim(account,request with {ConfigRevision=equal.ConfigRevision}));
        Reject("level_locked",()=>service.Claim(account,request with {Level=4}));
        Reject("growth_reward_unsupported",()=>service.Claim(account,request with {Level=3}));
        Reject("capacity_unverified",()=>service.Claim(account,request));
        Assert.Empty(repo.GrowthState(account).Claimed);
        Assert.Empty(rewards.Inventory(account).Items);
        Limits();
        async Task<string> Claim() => await Task.Run(()=>
        {
            try { service.Claim(account,request); return "ok"; }
            catch (GameFault error) { return error.Code; }
        });
        var results=await Task.WhenAll(Claim(),Claim());
        Assert.Single(results,x=>x=="ok");
        Assert.Single(results,x=>x is "already_claimed" or "stale_profile");
        Assert.Equal(4,Assert.Single(rewards.Inventory(account).Items).Quantity);
        Assert.Equal(3,Assert.Single(Inventory.Read(account).Equipment).Level);
        Assert.Equal(2,profiles.ReadRoster(account).Heroes.Count);
        Assert.Empty(repo.GrowthState(other).Claimed);
        Assert.True(service.Read(account).Entries.Last().Claimed);
        Reject("already_claimed",()=>service.Claim(account,request));
        Reject("stale_profile",()=>service.Claim(account,request with {Level=5}));
        var money=service.Claim(account,request with {Level=5,Revision=view.Revision+1});
        Assert.Equal(view.Revision+2,money.Revision);
        Assert.Equal(money.Revision,profiles.Read(account)!.Revision);
    }

    [Fact]
    public async Task ExpansionDebitsOnceChecksThresholdsAndSurvivesRestart()
    {
        BagPolicy policy = new(Revision,[new(1,1,2,2,0,[new(1,2),new(2,5)]),new(2,5,1,1,2,[new(1,3)])]);
        var store=new SqliteAssetRepository(database);
        store.InitializeBags(policy);
        var request=new ExpandBag("hero",0,1,Revision,Guid.NewGuid());
        var empty=store.Read(account,null,new Dictionary<int,FragmentRule>(),policy);
        Assert.Equal(1,empty.HeroCapacity);
        Assert.Equal(7,empty.EquipmentCapacity);
        Reject("bag_full",()=>rewards.Grant(id,new("fixture","hero","1"),new([],[],[new("hero",101,1,101)])));
        Reject("insufficient_gold",()=>store.Expand(account,request,policy));
        Reject("catalog_changed",()=>store.Expand(account,request with {PolicyRevision=new string('c',64)},policy));
        Reject("bag_changed",()=>store.Expand(account,request with {Purchases=1},policy));
        Assert.Equal(1,profiles.Read(account)!.Revision);
        rewards.Grant(id,new("fixture","gold","1"),new([new("gold",10)],[]));
        var both=await Task.WhenAll(Task.Run(()=>store.Expand(account,request,policy)),
            Task.Run(()=>store.Expand(account,request,policy)));
        Assert.Equal(both[0],both[1]);
        Assert.Equal(8,both[0].GoldAfter);
        Assert.Equal(3,both[0].Capacity);
        Reject("request_conflict",()=>store.Expand(account,request with {Bag="equipment"},policy));
        Reject("insufficient_gold",()=>store.Expand(other,request,policy));
        Reject("stale_profile",()=>store.Expand(account,request with {RequestId=Guid.NewGuid()},policy));
        var next=store.Expand(account,new("hero",1,2,Revision,Guid.NewGuid()),policy);
        Assert.Equal(5,next.GoldSpent);
        Assert.Equal(5,next.Capacity);
        Reject("bag_limit",()=>store.Expand(account,new("hero",2,3,Revision,Guid.NewGuid()),policy));
        var gear=store.Expand(account,new("equipment",0,3,Revision,Guid.NewGuid()),policy);
        Assert.Equal(0,gear.GoldAfter);
        Assert.Equal(8,gear.Capacity);
        profiles.Initialize();
        var restarted=new SqliteAssetRepository(new SqliteDatabase(path));
        restarted.InitializeBags(policy);
        Assert.Equal(both[0],restarted.Expand(account,request,null));
        Assert.Equal(4,profiles.Read(account)!.Revision);
        Assert.Equal(1,Inventory.Read(other).HeroCapacity);
        Assert.Equal(5,Inventory.Read(account).HeroCapacity);
        Assert.True(rewards.Grant(id,new("fixture","hero","1"),new([],[],[new("hero",101,1,101)])));
        using var db=database.Open();
        using var totals=Command(db,null,"SELECT sum(gold_spent) FROM bag_expansions WHERE character_id=$id",("$id",id));
        Assert.Equal(10L,totals.ExecuteScalar());
        using var fk=Command(db,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
    }

    [Fact]
    public void UnknownPurchasesAreNeverInferredFromAnExistingBagLimit()
    {
        Limits();
        BagPolicy policy = new(Revision,[new(1,3,2,2,0,[new(2,5)]),new(2,5,1,1,2,[new(1,3)])]);
        var store=new SqliteAssetRepository(database);
        store.InitializeBags(policy);
        var view=store.Read(account,null,new Dictionary<int,FragmentRule>(),policy);
        Assert.Empty(view.BagQuotes);
        Assert.Equal(1,view.EquipmentCapacity);
        Reject("capacity_unverified",()=>store.Expand(account,new("hero",0,1,Revision,Guid.NewGuid()),policy));
    }

    private static RefinementRules FixtureRefinement() => new([5000,1,12],[[0,1],[35,2],[45,5]],35,0,
        new(){[10201]=2,[10202]=5,[10203]=10,[10204]=20},new(){[3]=Enumerable.Repeat(10,12).ToArray()},
        new(){[113001]=new(1,4,3,[[4,3]],new(){[1]=new(1001,[[4,7]])},true)},
        [new(113001,0,0,1,true,new(){[10201]=5}),new(113001,1,0,10,true,new(){[10204]=5})]);

    [Fact]
    public async Task RefinementOwnsItsExpDebitsAndRetriesIndependentlyOfReinforcement()
    {
        var rules=FixtureRefinement();
        Assert.Equal(1,EquipmentService.Limit(rules,6,35));
        Assert.Equal(2,EquipmentService.Limit(rules,6,36));
        Assert.Equal(2,EquipmentService.Limit(rules,7,45));
        Assert.Equal(5,EquipmentService.Limit(rules,6,46));
        Assert.Equal(12,EquipmentService.Limit(rules,5,35));
        Assert.Equal(2,EquipmentService.Limit(rules,4,3));
        var config=path+".catalog.sqlite3";
        var service=new EquipmentService(new SqliteAssetRepository(database),catalog,new ConfigCatalog(config));
        using (var db=new SqliteDatabase(config).Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO active_config VALUES('equipment',$r),('refinement',$r);
                INSERT INTO equipment_rules VALUES($r,113001,2,1);
                INSERT INTO refinement_rules VALUES($r,$rules);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        ImportGate(22,35);
        rewards.Grant(id,new("fixture","materials","1"),new([], [new(10201,5),new(10202,2),new(10204,6)]));
        Change("INSERT INTO equipment_instances(character_id,template_id,level) VALUES($id,113001,3)");
        var item=Assert.Single(Inventory.Read(account).Equipment).Id;
        Reject("equipment_unavailable",()=>service.Refinement(other,item));
        Reject("refinement_locked",()=>service.Refinement(account,item));
        Change("UPDATE characters SET level=35 WHERE id=$id");
        RefinementQuote Read()=>service.Refinement(account,item);
        RefineEquipment Make(int steps,SortedDictionary<int,int>? costs=null)
        {
            var q=Read();
            return new(item,q.EquipmentRevision,steps,costs,q.Revision,q.ConfigRevision,Guid.NewGuid());
        }
        var locked=rules with {SingleLevel=36,MultiVip=2,
            Arms=new(){[113001]=rules.Arms[113001] with {ManualItemsOnly=null}}};
        using (var db=new SqliteDatabase(config).Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO catalog_revisions VALUES('locked','synthetic','test');
                INSERT INTO refinement_rules VALUES('locked',$rules);
                UPDATE active_config SET revision_id='locked' WHERE feature='refinement';
                """,("$rules",System.Text.Json.JsonSerializer.Serialize(locked)));
            tx.Commit();
        }
        Assert.False(Read().Manual);
        Assert.Empty(Read().Offers);
        Reject("refinement_vip_unverified",()=>service.Refine(account,Make(10)));
        Reject("refinement_single_locked",()=>service.Refine(account,Make(1)));
        Reject("refinement_cost_unknown",()=>service.Refine(account,Make(0,new(){[10201]=1})));
        var expired=Make(1);
        using (var db=new SqliteDatabase(config).Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"UPDATE active_config SET revision_id=$r WHERE feature='refinement'",("$r",Revision));
            tx.Commit();
        }
        Reject("catalog_changed",()=>service.Refine(account,expired));
        var request=Make(1);
        Assert.True(Assert.Single(Read().Offers).Affordable);
        Reject("invalid_refinement",()=>service.Refine(account,request with {Materials=new(){[10201]=1}}));
        Reject("stale_equipment",()=>service.Refine(account,request with {EquipmentRevision=2}));
        Reject("catalog_changed",()=>service.Refine(account,request with {ConfigRevision="old"}));
        Reject("invalid_material",()=>service.Refine(account,Make(0,new(){[10010]=1})));
        Reject("insufficient_materials",()=>service.Refine(account,Make(0,new(){[10202]=3})));
        Change("CREATE TRIGGER reject_refine BEFORE INSERT ON refinement_history BEGIN SELECT RAISE(ABORT,'fixture'); END");
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>service.Refine(account,request));
        Assert.Equal(5,Read().Materials[0].Quantity);
        Assert.Equal(0,Read().Level);
        Change("DROP TRIGGER reject_refine");
        var pair=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>service.Refine(account,request))));
        Assert.All(pair,r=>Assert.Equal(10,r.TotalExp));
        Assert.Equal(0,Read().Materials[0].Quantity);
        Reject("request_conflict",()=>service.Refine(account,request with {Steps=10}));
        Reject("stale_profile",()=>service.Refine(account,request with {RequestId=Guid.NewGuid()}));
        var ten=service.Refine(account,Make(10));
        Assert.Equal(11,ten.Level);
        Assert.Equal(110,ten.TotalExp);
        var partial=service.Refine(account,Make(0,new(){[10202]=1}));
        Assert.Equal(115,partial.TotalExp);
        Assert.Equal(5,Read().CurrentExp);
        Reject("refinement_overflow",()=>service.Refine(account,Make(0,new(){[10204]=1})));
        Assert.Equal(1,Read().Materials[3].Quantity);
        Assert.Equal(12,service.Refine(account,Make(0,new(){[10202]=1})).Level);
        Reject("refinement_limit",()=>service.Refine(account,Make(0,new(){[10204]=1})));
        var gear=Assert.Single(Inventory.Read(account).Equipment);
        Assert.Equal(3,gear.Level);
        Assert.Equal(12,gear.RefinementLevel);
        Assert.Equal(120,gear.RefinementTotalExp);
        Assert.Equal(5,gear.Revision);
    }

    [Fact]
    public async Task ReinforcementUsesServerOutcomesAtomicCopperAndOwnedEquipment()
    {
        var unlocks=new ConfigCatalog(path+".catalog.sqlite3");
        var service=new EquipmentService(new SqliteAssetRepository(database),catalog,unlocks);
        Change("INSERT INTO equipment_instances(character_id,template_id) VALUES($id,113001)");
        var item=Assert.Single(Inventory.Read(account).Equipment).Id;
        Reject("equipment_unavailable",()=>service.Quote(other,item));
        Reject("equipment_level_unknown",()=>service.Quote(account,item));
        rewards.Grant(id,new("fixture","fees","1"),new([new("copper",12)],[]));
        Change("UPDATE equipment_instances SET level=0 WHERE character_id=$id");
        using var db=new SqliteDatabase(path+".catalog.sqlite3").Open();
        var rules=new ReinforcementRules([15000,1,5],new(){[113001]=1},
            new(){[1]=new(){[0]=4,[2]=3,[3]=4,[4]=2}},null);
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO active_config VALUES('equipment',$r),('reinforcement',$r);
                INSERT INTO equipment_rules VALUES($r,113001,2,1);
                INSERT INTO reinforcement_rules VALUES($r,$rules);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        ImportGate(3,2);
        Reject("equipment_locked",()=>service.Quote(account,item));
        Change("UPDATE characters SET level=3 WHERE id=$id");
        var quote=service.Quote(account,item);
        Assert.Equal(4,quote.CurrentCost);
        Assert.Equal(5,quote.Limit);
        Assert.Empty(quote.Offers);
        var request=new ReinforceEquipment(item,1,"single",quote.Revision,quote.ConfigRevision,Guid.NewGuid());
        Reject("reinforcement_outcome_unknown",()=>service.Reinforce(account,request));
        using (var tx=db.BeginTransaction())
        {
            rules=rules with { Outcomes=[new(113001,0,"single",2),new(113001,2,"multi",5)] };
            Execute(db,tx,"UPDATE reinforcement_rules SET rules_json=$json",
                ("$json",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        Reject("catalog_changed",()=>service.Reinforce(account,request with {ConfigRevision="old"}));
        Reject("stale_equipment",()=>service.Reinforce(account,request with {EquipmentRevision=2}));
        Reject("reinforcement_outcome_unknown",()=>service.Reinforce(account,request with {Mode="multi"}));
        Change("CREATE TRIGGER fail_fee BEFORE INSERT ON equipment_reinforcements BEGIN SELECT RAISE(ABORT,'test'); END");
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>service.Reinforce(account,request));
        Assert.Equal(12,profiles.Read(account)!.Copper);
        Assert.Equal(0,service.Quote(account,item).Level);
        Change("DROP TRIGGER fail_fee");
        var pair=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>Task.Run(()=>service.Reinforce(account,request))));
        Assert.Equal(pair[0],pair[1]);
        Assert.Equal(8,pair[0].Balance);
        Assert.Equal(2,pair[0].NewLevel);
        Reject("request_conflict",()=>service.Reinforce(account,request with {Mode="multi"}));
        Reject("stale_profile",()=>service.Reinforce(account,request with {RequestId=Guid.NewGuid()}));
        var next=service.Quote(account,item);
        Assert.False(Assert.Single(next.Offers).Affordable);
        var multi=request with {Revision=next.Revision,EquipmentRevision=2,Mode="multi",RequestId=Guid.NewGuid()};
        Reject("insufficient_copper",()=>service.Reinforce(account,multi));
        Change("""
            UPDATE wallet_balances SET balance=9 WHERE character_id=$id AND currency_id='copper';
            UPDATE equipment_instances SET hero_id=(SELECT id FROM hero_instances WHERE character_id=$id AND is_main=1),
                position=2 WHERE character_id=$id;
            """);
        var result=service.Reinforce(account,multi);
        Assert.Equal(9,result.Copper);
        Assert.Equal(0,result.Balance);
        Assert.Equal("equipment_level_limit",service.Quote(account,item).Reason);
        var gear=Assert.Single(Inventory.Read(account).Equipment);
        Assert.Equal(2,gear.Position);
        Assert.Equal(5,gear.Level);
        Assert.Equal(3,gear.Revision);
    }

    [Fact]
    public void EquipmentLevelIsSpecificToGrantOrRecipeAndNeverRetroactive()
    {
        Limits();
        Change("UPDATE character_bag_limits SET capacity=4 WHERE character_id=$id AND bag='equipment'");
        var origin=new RewardOrigin("fixture","arms","1");
        var bundle=new RewardBundle([],[new(3113001,6)],[new("equipment",113001,1,InitialLevel:3)]);
        Assert.True(rewards.Grant(id,origin,bundle));
        Assert.False(rewards.Grant(id,origin,bundle));
        Reject("reward_payload_conflict",()=>rewards.Grant(id,origin,
            bundle with {Assets=[new("equipment",113001,1,InitialLevel:0)]}));
        Assert.Throws<ArgumentException>(()=>rewards.Grant(id,origin,
            bundle with {Assets=[new("hero",500,1,500,InitialLevel:1)]}));
        var legacy=Inventory.Compose(account,new(3113001,1,2,Revision,Guid.NewGuid()));
        using (var cfg=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=cfg.BeginTransaction())
        {
            Execute(cfg,tx,"INSERT INTO fragment_equipment_levels VALUES($r,3113001,0)",("$r",Revision));
            tx.Commit();
        }
        var request=new ComposeFragments(3113001,1,3,Revision,Guid.NewGuid());
        var created=Inventory.Compose(account,request);
        Assert.Equal(created.InstanceIds,Inventory.Compose(account,request).InstanceIds);
        var items=Inventory.Read(account).Equipment;
        Assert.Equal(3,items.Count);
        Assert.Equal(3,items.Single(x=>x.Level>0).Level);
        Assert.Null(items.Single(x=>x.Id==legacy.InstanceIds.Single()).Level);
        Assert.Equal(0,items.Single(x=>x.Id==created.InstanceIds.Single()).Level);
    }

    [Fact]
    public async Task SettlementAndCompositionAreAtomicOwnedAndReplayable()
    {
        var origin = new RewardOrigin("test","grant","1");
        var bundle = new RewardBundle([new("gold",3)], [new(50001,10),new(3113001,6),new(10006,2)],
            [new("hero",701,1,700),new("frame",9,1)]);
        Reject("capacity_unverified",()=>rewards.Grant(id,origin,bundle));
        Assert.Empty(rewards.Inventory(account).Items);
        Assert.Equal(0,profiles.Read(account)!.Gold);
        Limits();
        Assert.True(rewards.Grant(id,origin,bundle));
        Assert.False(rewards.Grant(id,origin,bundle));
        Assert.Equal([9],profiles.Read(account)!.OwnedFrames);
        Assert.Empty(profiles.Read(other)!.OwnedFrames);
        Assert.Equal(2,profiles.Read(account)!.Revision);
        Reject("frame_already_owned",()=>rewards.Grant(id,origin with { Key="duplicate" },new([new("gold",8)],[],[new("frame",9,1)])));
        Assert.Equal(3,profiles.Read(account)!.Gold);
        var request = new ComposeFragments(50001,1,2,Revision,Guid.NewGuid());
        Reject("insufficient_fragments",()=>Inventory.Compose(other,request with { Revision=1 }));
        Reject("recipe_unverified",()=>Inventory.Compose(account,request with { TemplateId=50002 }));
        Reject("catalog_changed",()=>Inventory.Compose(account,request with { ConfigRevision=new string('a',64) }));
        Reject("bag_full",()=>Inventory.Compose(account,request with { Count=2 }));
        var results = await Task.WhenAll(Task.Run(()=>Inventory.Compose(account,request)),
            Task.Run(()=>Inventory.Compose(account,request)));
        Assert.Equal(results[0].InstanceIds.Single(),results[1].InstanceIds.Single());
        Assert.Equal(3,profiles.ReadRoster(account).Heroes.Count);
        Assert.Equal(554,profiles.ReadRoster(account).Heroes.Single(x=>x.Id==results[0].InstanceIds.Single()).PrototypeId);
        Reject("request_conflict",()=>Inventory.Compose(account,request with { Count=2 }));
        Reject("stale_profile",()=>Inventory.Compose(account,request with { RequestId=Guid.NewGuid() }));
        Assert.Equal(5,Inventory.Read(account).Fragments.Single(x=>x.TemplateId==50001).Quantity);
        var gear = Inventory.Compose(account,new(3113001,1,3,Revision,Guid.NewGuid()));
        Assert.Equal(gear.InstanceIds.Single(),Assert.Single(Inventory.Read(account).Equipment).Id);
        Assert.Empty(Inventory.Read(other).Equipment);
        Reject("bag_full",()=>Inventory.Compose(account,new(3113001,1,4,Revision,Guid.NewGuid())));
        var item = Inventory.Compose(account,new(10006,1,4,Revision,Guid.NewGuid()));
        Assert.Equal(5,item.Revision);
        Assert.DoesNotContain(Inventory.Read(account).Fragments,x=>x.TemplateId==10006);
        Assert.Equal(1,rewards.Inventory(account).Items.Single(x=>x.TemplateId==10007).Quantity);
        profiles.Initialize();
        Assert.Equal(3,Inventory.Compose(account,request).Revision);
        Assert.Equal(5,profiles.Read(account)!.Revision);
        using var db = database.Open();
        using var fk = Command(db,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
        using var changes = Command(db,null,"SELECT count(*) FROM asset_changes");
        Assert.Equal(8L,changes.ExecuteScalar());
    }

    private void VerifyOpponentImport(AssetCatalog target,string directory,string input,string revision,CampaignRules campaign)
    {
        var service=new CampaignService(new SqliteCampaignReader(database),target,new SqliteAssetRepository(database),
            new ConfigCatalog(path+".catalog.sqlite3"));
        Reject("opponents_unverified",()=>service.Opponents(account,102));
        var a=new OpponentSlot(5,501,21,12,11);
        var b=new OpponentSlot(3,502,22,12,11);
        var first=new StageOpponents(102,51,[a,b]);
        var second=new StageOpponents(101,52,[a]);
        void Save(params StageOpponents[] rows)
        {
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",campaignOpponents=rows},
                System.Text.Json.JsonSerializerOptions.Web));
            target.Initialize(directory,input);
        }
        target.Initialize(directory,Path.Combine(AppContext.BaseDirectory,"Fixtures","opponent-reader.fixture.json"));
        var projected=service.Opponents(account,102);
        Assert.Equal(first.Members,projected.Team.Members);
        Assert.Equal(first.TeamId,projected.Team.TeamId);
        Save(first,second);
        var displayed=service.Opponents(account,102);
        Save(first with {Members=[a with {MonsterId=10001110101},b]},second);
        Assert.Equal(10001110101,service.Opponents(account,102).Team.Members[0].MonsterId);
        Save(first,second);
        Assert.NotEqual(projected.OpponentRevision,displayed.OpponentRevision);
        Assert.Equal(revision,displayed.CampaignRevision);
        Assert.Equal(51,displayed.Team.TeamId);
        Assert.Equal([5,3],displayed.Team.Members.Select(m=>m.Position));
        Assert.Null(target.Opponents(102,"stale"));
        Reject("campaign_locked",()=>service.Opponents(account,101));
        Reject("campaign_locked",()=>service.Opponents(account,104));
        Reject("missing_character",()=>service.Opponents("missing",102));
        Save(second,first);
        Assert.Equal(displayed.OpponentRevision,service.Opponents(account,102).OpponentRevision);
        Assert.Throws<InvalidDataException>(()=>Save(first));
        // The same progress and team must survive ticket changes, a failed import
        // and a rollback to the original campaign document.
        var owner=profiles.Read(other)!;
        Change($"""
            UPDATE campaign_state SET catalog_revision='{revision}' WHERE character_id={owner.Uid};
            INSERT INTO campaign_chapters VALUES({owner.Uid},1000,1),({owner.Uid},1001,0);
            INSERT INTO campaign_attempts VALUES({owner.Uid},1000,102,0,1,4102444800);
            """);
        var before=service.Read(other);
        Assert.NotNull(before.SweepRevision);
        var state=new SqliteCampaignReader(database).Read(other);
        state.Best[102]=new(1000,3,0,revision);
        string WithTicket(int? ticket,bool reject=false)
        {
            var doc=new {version="1.4.4199",campaign=campaign with {SweepItemId=ticket},
                campaignOpponents=reject ? new[]{first} : new[]{first,second}};
            File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(doc,System.Text.Json.JsonSerializerOptions.Web));
            if (reject) Assert.Throws<InvalidDataException>(()=>target.Initialize(directory,input));
            else target.Initialize(directory,input);
            var current=service.Read(other);
            Assert.Equal("ok",current.Status);
            Assert.Equal(revision,current.ConfigRevision);
            Assert.Equal(before.Revision,current.Revision);
            Assert.Equal(1,current.Chapters[0].Passed);
            Assert.Equal(2,current.Chapters[0].Stages[0].Remaining);
            Assert.Equal(3,CampaignService.Evaluate(state,target.Campaign()).Chapters[0].Stages[0].Stars);
            Assert.Equal(displayed.OpponentRevision,service.Opponents(other,102).OpponentRevision);
            Assert.NotNull(current.SweepRevision);
            return current.SweepRevision;
        }
        var firstTicket=WithTicket(10010);
        Assert.NotEqual(before.SweepRevision,firstTicket);
        Assert.Equal(firstTicket,WithTicket(10012,reject:true));
        Assert.Equal(10010,target.Campaign()!.Value.Rules.SweepItemId);
        var replacement=WithTicket(10012);
        Assert.NotEqual(firstTicket,replacement);
        Assert.Equal(10012,target.Campaign()!.Value.Rules.SweepItemId);
        Assert.Equal(firstTicket,WithTicket(10010));
        Assert.Equal(before.SweepRevision,WithTicket(null));
        Assert.Null(target.Campaign()!.Value.Rules.SweepItemId);
        foreach (var bad in new[]{first,second with {StageId=999},second with {TeamId=999},second with {TeamId=51},
            second with {Members=[]},second with {Members=[a,a]},second with {Members=[a with {Position=1}]},
            second with {Members=[a with {MonsterId=999}]},second with {Members=[a with {PrototypeId=999}]},
            second with {Members=[a with {PrototypeId=22}]},second with {Members=[a with {CommonSkill=11}]},
            second with {Members=[a with {AngrySkill=999}]}})
        {
            Assert.Throws<InvalidDataException>(()=>Save(first,bad));
            Assert.Equal(displayed.OpponentRevision,service.Opponents(account,102).OpponentRevision);
        }
        var changed=campaign with {Chapters=[campaign.Chapters[0] with {Level=2},..campaign.Chapters.Skip(1)]};
        File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",campaign=changed}));
        target.Initialize(directory,input);
        Assert.Null(target.Opponents(102,revision));
        Assert.Equal("catalog_changed",service.Read(other).Status);
        Assert.Null(target.Opponents(102,target.Campaign()!.Value.Revision));
        File.WriteAllText(input,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",campaign}));
        target.Initialize(directory,input);
        Assert.Equal(displayed.OpponentRevision,service.Opponents(account,102).OpponentRevision);
        Assert.Equal(before.SweepRevision,service.Read(other).SweepRevision);
    }

    private void VerifyBattleImport(AssetCatalog target,string directory,string input)
    {
        void ImportSkills(string rows)
        {
            File.WriteAllText(input,"{\"version\":\"1.4.4199\",\"battleSkills\":["+rows+"]}");
            target.Initialize(directory,input);
        }
        const string firstSkill="""
            {"id":11,"type":1,"before":[41],"after":[42],"phases":[4000,6000],"children":[12],"initial":[[2,9]],"growth":[[2,3]]}
            """;
        const string childSkill="""
            {"id":12,"type":2,"before":[],"after":[],"phases":[],"children":[],"initial":[],"growth":[]}
            """;
        Assert.Null(target.BattleSkills());
        ImportSkills(firstSkill+","+childSkill);
        var skillCatalog=target.BattleSkills()!.Value;
        var prepared=new SkillSetup(skillCatalog.Definitions,
            [new SkillInput{Id=11,Level=3}]);
        Assert.Equal(15,prepared.Angry!.Attributes[2]);
        Assert.Equal(12,prepared.Ordered[1].Id);
        ImportSkills(childSkill+","+firstSkill);
        Assert.Equal(skillCatalog.Revision,target.BattleSkills()!.Value.Revision);
        const string oldRules="""
            [{"id":11,"type":1,"executeCount":null,"trigger":null,"phases":[4000,6000],"children":[12],"before":[41],"after":[42],"initial":[[2,9]],"growth":[[2,3]]},{"id":12,"type":2,"executeCount":null,"trigger":null,"phases":[],"children":[],"before":[],"after":[],"initial":[],"growth":[]}]
            """;
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(oldRules))),skillCatalog.Revision);
        string WithRage(string json,string fields)=>json.Replace("\"before\":",fields+",\"before\":");
        const string rage="\"channel\":3,\"rageCost\":120";
        ImportSkills(WithRage(firstSkill,rage)+","+childSkill);
        var loaded=target.BattleSkills()!.Value;
        Assert.NotEqual(skillCatalog.Revision,loaded.Revision);
        var moves=new SkillSetup(loaded.Definitions,[new SkillInput{Id=11},new SkillInput{Id=12}]);
        var role=new RoundRole(1,2,false,moves,new CombatRestrictions(),150,200,1);
        var queue=new PveRoundQueue([role],1);
        queue.QueueRage(true,81,80);
        Assert.Equal(1,queue.Count);
        queue.QueueRage(true,80,80);
        Assert.Same(moves.Angry,queue.Next().Skill);
        Assert.Equal((true,-120d),queue.ResolveCast(1,null));
        Assert.Equal(30d,role.Power);
        const string selector="""
            "target":{"id":102,"type":1,"area":3,"removeCaster":0,"special":7,"number":1,"range":[]}
            """;
        var direct=WithRage(firstSkill,rage+","+selector)+","+WithRage(childSkill,selector);
        ImportSkills(direct);
        var targeted=target.BattleSkills()!.Value;
        Assert.NotEqual(loaded.Revision,targeted.Revision);
        Assert.Equal(102,targeted.Definitions[11].Target!.Id);
        Assert.Equal(7,targeted.Definitions[12].Target!.Special);
        foreach (var bad in new[]{direct.Replace("102","103"),direct.Replace("\"area\":3","\"area\":6"),
            WithRage(firstSkill,rage+","+selector)+","+WithRage(childSkill,selector.Replace("\"number\":1","\"number\":2")),
            direct.Replace("\"range\":[]","\"range\":[1]")})
        {
            Assert.Throws<InvalidDataException>(()=>ImportSkills(bad));
            Assert.Equal(targeted.Revision,target.BattleSkills()!.Value.Revision);
        }
        ImportSkills(WithRage(firstSkill,rage)+","+childSkill);
        foreach (var bad in new[]{WithRage(firstSkill,"\"channel\":3")+","+childSkill,
            WithRage(firstSkill,"\"rageCost\":120")+","+childSkill,
            WithRage(firstSkill,rage.Replace("120","-1"))+","+childSkill,
            firstSkill+","+WithRage(childSkill,rage)})
        {
            Assert.Throws<InvalidDataException>(()=>ImportSkills(bad));
            Assert.Equal(loaded.Revision,target.BattleSkills()!.Value.Revision);
        }
        ImportSkills(firstSkill+","+childSkill);
        Assert.Equal(skillCatalog.Revision,target.BattleSkills()!.Value.Revision);
        foreach (var invalid in new[]{firstSkill,childSkill,firstSkill+","+firstSkill,
            firstSkill.Replace("[41]","[43]")+","+childSkill,firstSkill.Replace("6000","6001")+","+childSkill,
            firstSkill.Replace("[2,9]","[31,9]")+","+childSkill,firstSkill.Replace("11","13")+","+childSkill})
        {
            Assert.Throws<InvalidDataException>(()=>ImportSkills(invalid));
            Assert.Equal(skillCatalog.Revision,target.BattleSkills()!.Value.Revision);
        }
        const string trigger="""
            "type":3,"trigger":{"condition":9,"damageType":1,"roundLimit":1,"revive":0,"motion":0,"opposeDebuff":0,"target":{"id":101,"type":1,"area":1,"removeCaster":0,"range":[]}}
            """;
        var numeric=firstSkill.Replace("\"type\":1",trigger)+","+childSkill;
        Assert.Throws<InvalidDataException>(()=>ImportSkills(WithRage(firstSkill.Replace("\"type\":1",trigger),selector)+","+childSkill));
        Assert.Throws<InvalidDataException>(()=>ImportSkills(firstSkill.Replace("\"type\":1",trigger)+","+
            WithRage(childSkill,selector.Replace("102","101"))));
        ImportSkills(numeric);
        var revisedSkills=target.BattleSkills()!.Value;
        Assert.NotEqual(skillCatalog.Revision,revisedSkills.Revision);
        var actor=new SkillSetup(revisedSkills.Definitions,
            [new SkillInput{Id=11}]);
        Assert.Equal(9999,Assert.Single(actor.Triggers).Trigger!.Remaining);
        foreach (var invalid in new[]{numeric.Replace("\"type\":3","\"type\":2"),
            numeric.Replace("\"roundLimit\":1","\"roundLimit\":-1"),numeric.Replace("\"motion\":0","\"motion\":2"),
            numeric.Replace("\"motion\":0","\"script\":1"),numeric.Replace("\"damageType\":1,",""),
            numeric.Replace("\"id\":101","\"id\":103"),numeric.Replace("\"range\":[]","\"range\":[1]"),
            numeric.Replace("\"opposeDebuff\":0","\"opposeDebuff\":2"),
            numeric.Replace("\"area\":1","\"area\":5"),numeric.Replace("\"type\":2",trigger.Replace("\"area\":1","\"area\":2"))})
        {
            Assert.Throws<InvalidDataException>(()=>ImportSkills(invalid));
            Assert.Equal(revisedSkills.Revision,target.BattleSkills()!.Value.Revision);
        }
        // Exact JSON emitted by the opt-in APK using synthetic strings in the LuaJIT harness.
        target.Initialize(directory,Path.Combine(AppContext.BaseDirectory,"Fixtures","skill-reader.fixture.json"));
        var projected=target.BattleSkills()!.Value;
        Assert.NotEqual(revisedSkills.Revision,projected.Revision);
        var setup=new SkillSetup(projected.Definitions,[new SkillInput{Id=11,Level=2}]);
        Assert.Equal([11,12,12],setup.Ordered.Select(x=>x.Id));
        Assert.Equal(1.5,setup.Triggers.Single().Attributes[2]);
        Assert.Equal(0,setup.Triggers.Single().Trigger!.Remaining);
        var caster=new TargetRole(6,4,2,false,true,false,20,30,0,_=>0);
        var enemy=new TargetRole(12,7,2,true,false,false,30,40,0,_=>0);
        var owner=new TriggerOwner(setup,6,new Dictionary<int,int>(),new Dictionary<int,int>());
        var binding=SkillTriggers.BindRanges(new BattleTargets([caster,enemy],[],[]),[(owner,caster)],
            (_,_,_)=>throw new InvalidOperationException("Single target must not consume RNG."));
        Assert.True(binding(enemy)(owner,setup.Triggers.Single()));
        Assert.False(binding(caster)(owner,setup.Triggers.Single()));
        const string restrictions="""
            {"id":41,"effectState":4,"sameCastType":1,"effectTrigger":0,"jingli":0,"banCommon":1,"banAngry":0,"banTrigger":1,"force":0,"durations":[[2,1]]}
            """;
        const string dodge="""
            {"id":42,"effectState":163,"sameCastType":1,"effectTrigger":0,"jingli":1,"banCommon":0,"banAngry":0,"banTrigger":0,"force":1,"durations":[[1,1]],"unlimited":0,"charges":1}
            """;
        void Buffs(string entries)
        {
            File.WriteAllText(input,"{\"version\":\"1.4.4199\",\"battleSkills\":["+numeric+"],\"battleBuffs\":["+entries+"]}");
            target.Initialize(directory,input);
        }
        Buffs(restrictions+","+dodge);
        var timed=target.BattleSkills()!.Value;
        Assert.Equal(2,timed.Buffs.Count);
        var prior=timed.Revision;
        Assert.NotEqual(projected.Revision,prior);
        Buffs(dodge+","+restrictions);
        Assert.Equal(prior,target.BattleSkills()!.Value.Revision);
        var testState=new CombatRestrictions();
        var random=new BattleRandom([1],1);
        var preparedTrigger=new SkillSetup(timed.Definitions,[new SkillInput{Id=11}]).Triggers.Single();
        int instance=1000;
        foreach (var (id,_) in preparedTrigger.Before.Concat(preparedTrigger.After))
            Assert.NotNull(BuffTiming.TryApply(timed.Buffs[id],testState,++instance,1,2,10000,random.Next));
        Assert.Equal(["R_3","R_4","R_4"],random.Trace.Select(r=>r.Tag));
        Assert.Equal(1,testState.Trigger);
        Assert.True(testState.ConsumeForceDodge());
        Assert.False(testState.ConsumeForceDodge());
        Assert.Throws<InvalidDataException>(()=>ImportSkills(numeric));
        foreach (var bad in new[]{restrictions,dodge,restrictions+","+restrictions,
            restrictions+","+dodge.Replace("\"charges\":1","\"charges\":null"),
            restrictions+","+dodge.Replace("\"unlimited\":0","\"unlimited\":1"),
            restrictions.Replace("\"effectState\":4","\"effectState\":5")+","+dodge,
            restrictions.Replace("[2,1]","[2,0]")+","+dodge,
            restrictions.Replace("\"sameCastType\":1","\"sameCastType\":2")+","+dodge})
        {
            Assert.Throws<InvalidDataException>(()=>Buffs(bad));
            Assert.Equal(prior,target.BattleSkills()!.Value.Revision);
        }
        string Policy(int mode,string fields)=>restrictions.Replace("\"sameCastType\":1",
            $"\"sameCastType\":{mode},\"prototype\":15,\"priority\":2,\"type\":2,\"specialImmune\":0"+fields);
        var replace=Policy(2,",\"baseCount\":1");
        var peer=dodge.Replace("\"id\":42","\"id\":42,\"prototype\":15,\"priority\":2");
        foreach (var blocked in new[]{replace+","+dodge,replace+","+peer,Policy(3,"")+","+dodge,
            Policy(4,",\"limit\":0")+","+dodge,Policy(6,"")+","+dodge})
        {
            Assert.Throws<InvalidDataException>(()=>Buffs(blocked));
            Assert.Equal(prior,target.BattleSkills()!.Value.Revision);
        }
        Buffs(replace+","+peer.Replace("\"priority\":2","\"priority\":2,\"baseCount\":1"));
        var replaced=target.BattleSkills()!.Value;
        Assert.NotEqual(prior,replaced.Revision);
        var applied=new CombatRestrictions();
        var priorDodge=BuffTiming.TryApply(replaced.Buffs[42],applied,1001,1,0,10000,random.Next);
        Assert.NotNull(priorDodge);
        var blockedByType=new BuffImmunity{BlocksDebuffs=true};
        Assert.Null(BuffTiming.TryApply(replaced.Buffs[41],applied,1002,1,0,10000,random.Next,blockedByType));
        Assert.True(priorDodge.Active);
        Assert.NotNull(BuffTiming.TryApply(replaced.Buffs[41],applied,1002,1,0,10000,random.Next));
        Assert.False(priorDodge.Active);
        Assert.Equal(0,applied.ForceDodge);
        Assert.Equal(1,applied.Trigger);

        // Synthetic combat row. Keep the existing buff IDs when upgrading the catalog.
        const string attack="""
            "channel":1,"attack":{"damageType":2,"skipDodge":1,"skipCrit":0,"skipParry":0,"special":0,"replaceBase":0}
            """;
        const string damage="""
            {"critical":[103,104,102,9100,7300,7200],"hit":[101,102,100,9700,7500,7100],
             "parry":[105,106,200,9500],"physical":[2,3],"spell":[4,5],"commonTeam":[7100,4600,2300],
             "rageTeam":[10000,6200,3100],"floatingDamage":400,"environmentLimit":700,
             "shatterDefense":2300,"dodgeReduction":3700}
            """;
        var directRules=WithRage(firstSkill,rage+","+selector)+","+WithRage(childSkill,selector+","+attack);
        var states=replace+","+peer.Replace("\"priority\":2","\"priority\":2,\"baseCount\":1");
        var document="{\"version\":\"1.4.4199\",\"battleSkills\":["+directRules+
            "],\"battleBuffs\":["+states+"],\"battleDamage\":"+damage+"}";
        void ImportDamage(string json)
        {
            File.WriteAllText(input,json);
            target.Initialize(directory,input);
        }
        ImportDamage(document);
        var combat=target.BattleSkills()!.Value;
        Assert.NotEqual(replaced.Revision,combat.Revision);
        Assert.Equal(2,combat.Buffs.Count);
        Assert.Equal(7100,combat.Damage!.CommonTeam[0]);
        var basic=new SkillSetup(combat.Definitions,[new SkillInput{Id=12}]).Common!;
        var unit=new AttackUnit(_=>0,1,false,false,10000,100,0);
        var reaction=PveAttack.Determine(unit,unit,basic,combat.Damage,1,new BattleRandom([2],1),new CombatRestrictions());
        Assert.True(reaction.Hit);
        Assert.Equal(71,reaction.Damage);
        foreach (var bad in new[]{ document.Replace("103,104","0,104"),document.Replace("7100,4600,2300",""),
                 document.Replace("\"skipDodge\":1","\"skipDodge\":2"),document.Replace("400,\"environment","-1,\"environment"),
                 document.Replace("\"channel\":1,",""),document.Replace(",\"battleDamage\":"+damage,""),
                 document.Replace("\"hit\":","\"unknown\":"),document.Replace(directRules,direct) })
        {
            Assert.Throws<InvalidDataException>(()=>ImportDamage(bad));
            Assert.Equal(combat.Revision,target.BattleSkills()!.Value.Revision);
        }
        Assert.Null(combat.Grid);
        string Grid(string value)=>document[..^1]+",\"battleGrid\":"+value+"}";
        const string positions="[6,0,24,8,11,17]";
        foreach (var invalid in new[]{"[]","null","[6,0,24,8,11]","[6,0,24,8,11,6]","[6,-1,24,8,11,17]",
            "[6,0,25,8,11,17]","[6,0,24,8,11,true]","[6,0,24,8,11,17,18]","[6,0,24,8,11,\"17\"]"})
        {
            Assert.Throws<InvalidDataException>(()=>ImportDamage(Grid(invalid)));
            Assert.Equal(combat.Revision,target.BattleSkills()!.Value.Revision);
        }
        Assert.Throws<InvalidDataException>(()=>ImportDamage(Grid(positions).Replace(",\"battleDamage\":"+damage,"")));
        Assert.Throws<InvalidDataException>(()=>ImportDamage("{\"version\":\"1.4.4199\",\"battleGrid\":"+positions+"}"));
        ImportDamage(Grid(positions));
        var mapped=target.BattleSkills()!.Value;
        Assert.NotEqual(combat.Revision,mapped.Revision);
        Assert.Equal(6,mapped.Grid![3]);
        Assert.Equal(0,mapped.Grid[6]);
        Assert.Equal(24,mapped.Grid[9]);
        Assert.Null(target.BattleSkills(combat.Revision)!.Value.Grid);
        Assert.Throws<InvalidDataException>(()=>ImportDamage(document));
        Assert.Equal(mapped.Revision,target.BattleSkills()!.Value.Revision);
        const string hero="""{"templateId":500,"prototypeId":500,"common":12,"angry":11,"awakeCommon":12}""";
        string Bind(string body,string row)=>body[..^1]+",\"battleHeroes\":["+row+"]}";
        foreach (var bad in new[]{"","null",hero+","+hero,hero.Replace("500","999"),hero.Replace("prototypeId\":500","prototypeId\":501"),
            hero.Replace("12","11"),hero.Replace("11","12"),hero.Replace("Common\":12","Common\":11"),
            hero.Replace("Common\":12","Common\":999"),hero.Replace("Common\":12","Angry\":12")})
        {
            Assert.Throws<InvalidDataException>(()=>ImportDamage(Bind(Grid(positions),bad)));
            Assert.Equal(mapped.Revision,target.BattleSkills()!.Value.Revision);
        }
        ImportDamage(Bind(Grid(positions),hero));
        var heroes=target.BattleSkills()!.Value;
        Assert.Null(target.BattleSkills(mapped.Revision)!.Value.Heroes);
        Assert.NotEqual(mapped.Revision,heroes.Revision);
        Assert.Equal(500,heroes.Heroes![500].PrototypeId);
        Assert.Equal((12,11,1),heroes.Heroes[500].Select(false,new(true,false,false,null,null,null,null)));
        foreach (var rejected in new[]{Grid(positions),Bind(Grid(positions),hero.Replace("prototypeId\":500","prototypeId\":502")),
            Bind(Grid(positions),hero.Replace(",\"awakeCommon\":12",""))})
        {
            Assert.Throws<InvalidDataException>(()=>ImportDamage(rejected));
            Assert.Equal(heroes.Revision,target.BattleSkills()!.Value.Revision);
        }
        VerifyDirectReplay(target,heroes.Revision,()=>ImportDamage(
            Bind(Grid("[0,6,24,8,11,17]").Replace("7100,4600","7200,4600"),hero)));
    }

    private void VerifyDirectReplay(AssetCatalog target,string revision,Action activateNext)
    {
        var service=new DirectWaveReplay(target);
        WaveFighter Member(int id,bool enemy)=>new(id,6,enemy,100,100,0,100,1,id,false,
            10000,100,0,0,0,0,new(){[7]=50,[35]=15},new WaveSkill(12,1),null);
        var start=new WaveStart(1,3,false,true,[7,55],2,[Member(1,false),Member(2,true)]);
        var bytes=service.Run(start,revision);
        Assert.Equal(bytes,service.Run(start,revision));
        var hash=System.Security.Cryptography.SHA256.HashData(bytes);
        service.Verify(bytes,hash);
        var text=System.Text.Encoding.UTF8.GetString(bytes);
        using var doc=System.Text.Json.JsonDocument.Parse(bytes);
        var root=doc.RootElement;
        Assert.Equal(FightConclusion.Win,root.GetProperty("result").GetInt32());
        Assert.Equal(3,root.GetProperty("turns").GetArrayLength());
        Assert.Equal(71,root.GetProperty("turns")[0].GetProperty("hits")[0].GetProperty("damage").GetDouble());
        Assert.Equal("R_8",root.GetProperty("draws")[0].GetProperty("tag").GetString());
        Assert.Throws<InvalidDataException>(()=>service.Run(start with {Wave=3},revision));
        Assert.Throws<InvalidDataException>(()=>service.Run(start with {
            Fighters=[Member(1,false) with {Angry=new WaveSkill(11,1)},Member(2,true)]},revision));
        activateNext();
        var next=target.BattleSkills()!.Value.Revision;
        Assert.NotEqual(revision,next);
        Assert.Throws<InvalidDataException>(()=>service.Run(start,revision));
        var newer=service.Run(start,next);
        Assert.Contains("\"damage\":72",System.Text.Encoding.UTF8.GetString(newer));
        Assert.Throws<InvalidDataException>(()=>service.Verify(newer,hash));

        var database=new SqliteDatabase(path+".reviewed.sqlite3");
        var reopened=new DirectWaveReplay(new AssetCatalog(database));
        reopened.Verify(bytes,hash);
        foreach (string changed in new[]{text.Replace("\"result\":50","\"result\":10"),
            text.Replace("\"damage\":71","\"damage\":70"),text.Replace("R_8","R_9"),
            text.Replace("\"seeds\":[7,55]","\"seeds\":[7,56]"),text.Replace(revision,next),
            text.Replace(revision,new string('0',64)),text.Replace("direct-pve-1","direct-pve-2"),
            text.Replace("\"result\":50","\"result\":50,\"result\":50")})
        {
            Assert.NotEqual(text,changed);
            var modified=System.Text.Encoding.UTF8.GetBytes(changed);
            var checksum=System.Security.Cryptography.SHA256.HashData(modified);
            Assert.Throws<InvalidDataException>(()=>reopened.Verify(modified,checksum));
        }
        using var db=database.Open();
        using var tx=db.BeginTransaction();
        Execute(db,tx,"UPDATE battle_skill_rules SET rules_json='[]' WHERE revision_id=$r",("$r",revision));
        tx.Commit();
        Assert.Throws<InvalidDataException>(()=>reopened.Verify(bytes,hash));
        Assert.Equal(next,target.BattleSkills()!.Value.Revision);
    }

    private void VerifySaleImport(string directory)
    {
        var store=new SqliteDatabase(path+".sales.sqlite3");
        var prices=new AssetCatalog(store);
        var input=Path.Combine(directory,"sale-fixture.json");
        const string doc="""
            {"version":"1.4.4199","itemSales":{"limit":2,"items":[
              {"templateId":10010,"sell":1,"currencyType":1,"unitPrice":7},
              {"templateId":20001,"sell":1,"currencyType":1,"unitPrice":5}]}}
            """;
        void Import(string text) { File.WriteAllText(input,text); prices.Initialize(directory,input); }
        Import(doc);
        var rev=prices.ItemSales()!.Value.Revision;
        // Exercise the staging contract only on this disposable fixture database.
        string Digest() => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(input)));
        Assert.Throws<InvalidDataException>(()=>prices.Initialize(directory,input,rulesSha256:Digest()));
        var declared=doc.Replace("\"version\"","\"origin\":\"authored\",\"version\"");
        File.WriteAllText(input,declared);
        var pin=Digest();
        prices.Initialize(directory,input,rulesSha256:pin);
        File.WriteAllText(input,declared.Replace("Price\":7","Price\":8"));
        Assert.Throws<InvalidDataException>(()=>prices.Initialize(directory,input,rulesSha256:pin));
        File.WriteAllText(input,declared.Replace("authored","fixture"));
        Assert.Throws<InvalidDataException>(()=>prices.Initialize(directory,input,rulesSha256:Digest()));
        Assert.Equal(rev,prices.ItemSales()!.Value.Revision);
        foreach (var bad in new[]{doc.Replace("10010","20001"),doc.Replace("10010","19998"),
            doc.Replace("20001","50001"),doc.Replace("sell\":1","sell\":0"),doc.Replace("Price\":7","Price\":0"),
            doc.Replace("limit\":2","limit\":0"),doc.Replace("Type\":1","Type\":2"),doc.Replace("Type\":1","Type\":35")})
            Assert.Throws<InvalidDataException>(()=>Import(bad));
        var reopened=new AssetCatalog(store);
        reopened.Initialize(null);
        var saved=reopened.ItemSales()!.Value;
        Assert.Equal(rev,saved.Revision);
        Assert.Equal(2,saved.Limit);
        Assert.Equal(7,saved.Rules[10010].UnitPrice);
    }

    [Fact]
    public void WholeStackSaleIsOwnedAtomicAndReplayableAfterRestart()
    {
        var rules=new ItemSalePolicy(2,[new(10010,1,1,7),new(20001,1,1,5),new(10012,1,2,3)]);
        using (var config=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=config.BeginTransaction())
        {
            Execute(config,tx,"INSERT INTO item_sale_rules VALUES($r,$doc); INSERT INTO active_config VALUES('item_sales',$r)",
                ("$r",Revision),("$doc",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        var service=new AssetInventory(new SqliteAssetRepository(database),catalog);
        var bag=new ItemBag(new SqliteInventoryReader(database),catalog);
        var wallet=new SqliteWalletReader(database);
        Change("INSERT INTO inventory_stacks VALUES($id,10010,3),($id,20001,4),($id,10012,1),($id,10015,2)");
        var snapshot=bag.Read(account);
        Assert.Equal(2,snapshot.SaleLimit);
        Assert.Null(snapshot.Items.Single(i=>i.TemplateId==10015).Sale);
        var copper=wallet.Read(account).Balances["copper"];
        var request=new SellItems([new(20001,4),new(10010,3)],snapshot.Revision,snapshot.SaleRevision!,Guid.NewGuid());
        Reject("sale_stack_changed",()=>service.Sell(other,request with {Revision=bag.Read(other).Revision}));
        Reject("catalog_changed",()=>service.Sell(account,request with {ConfigRevision=new string('a',64)}));
        Reject("sale_limit",()=>service.Sell(account,request with {Stacks=[..request.Stacks,new(10012,1)]}));
        Reject("invalid_sale",()=>service.Sell(account,request with {Stacks=[new(10010,3),new(10010,3)]}));
        Reject("sale_unverified",()=>service.Sell(account,request with {Stacks=[new(10010,3),new(10012,1)]}));
        Reject("sale_unverified",()=>service.Sell(account,request with {Stacks=[new(10010,3),new(10015,2)]}));
        Reject("sale_stack_changed",()=>service.Sell(account,request with {Stacks=[new(10010,3),new(20001,3)]}));
        Assert.Equal(copper,wallet.Read(account).Balances["copper"]);
        Assert.Equal(snapshot.Revision,bag.Read(account).Revision);
        var result=service.Sell(account,request);
        Assert.Equal(new SaleReceipt(snapshot.Revision+1,2,"copper",41),result);
        var fresh=new AssetInventory(new SqliteAssetRepository(new SqliteDatabase(path)),catalog);
        Assert.Equal(result,fresh.Sell(account,request with {Stacks=request.Stacks.Reverse().ToArray()}));
        Reject("request_conflict",()=>fresh.Sell(account,request with {Stacks=[new(10010,3)]}));
        Reject("stale_profile",()=>fresh.Sell(account,request with {RequestId=Guid.NewGuid()}));
        Assert.Equal(copper+41,wallet.Read(account).Balances["copper"]);
        Assert.Equal(new[]{10012,10015},bag.Read(account).Items.Select(i=>i.TemplateId));
    }

    private void VerifyContentImport(string directory)
    {
        var db=new SqliteDatabase(path+".content.sqlite3");
        var assets=new AssetCatalog(db);
        var pack=Path.Combine(directory,"fixture-content.json");
        var rules=Path.Combine(directory,"fixture-reward.json");
        string config="""
            {"version":"1.4.4199","origin":"fixture","templates":[
              {"kind":"hero","templateId":900001,"quality":2,"prototypeId":900001,"name":"Hero","key":"test.hero",
               "path":"gameImage/icon/hero/hero.png","sha256":"HASH","height":80,"width":80,
               "motionKey":"hero_1","motionSha256":"HASH","modelDisplay":{"detail":{"scale":1.1}},
               "display":{"roster":{"scale":0.9,"crop":[0,1,80,79]},"reward":{"anchor":[0.5,1],"aspect":"fit"}}},
              {"kind":"equipment","templateId":179999,"quality":2,"equipType":2,"name":"Armor","key":"test.gear",
               "path":"gameImage/icon/ArmSmall/gear.png","sha256":"HASH","height":80,"width":80},
              {"kind":"item","templateId":19999,"quality":2,"bagType":1,"name":"Item","key":"test.item",
               "path":"gameImage/icon/item/item.png","sha256":"HASH","height":80,"width":80}]}
            """.Replace("HASH",new string('a',64));
        const string prizes="""
            {"version":"1.4.4199","directUse":[{"templateId":20001,"minimumLevel":1,"limitUse":true,
             "mode":"fixedUnrestricted","rewards":[{"type":5,"templateId":900001,"amount":1,"prototypeId":900001},
             {"type":4,"templateId":179999,"amount":1,"initialLevel":1},{"type":4,"templateId":19999,"amount":2}]}]}
            """;
        File.WriteAllText(pack,config);
        File.WriteAllText(rules,prizes);
        Assert.Throws<InvalidDataException>(()=>assets.Initialize(directory,rules,pack));
        assets.Initialize(directory,rules,pack,true);
        var revision=assets.ContentRevision;
        Assert.Equal(64,revision!.Length);
        Assert.Equal(2,assets.Equipment().Types[179999]);
        Assert.Equal(3,assets.DirectUse()!.Value.Rules[20001].Rewards.Length);
        var stages=new CampaignRules([
            new(1000,1,1,null,null,[new(101,1)]),new(1001,1,1,null,null,[new(102,3)]),
            new(2001,2,1,null,null,[new(104,3)])],null,19999);
        void Ticket(CampaignRules campaign)
        {
            File.WriteAllText(rules,System.Text.Json.JsonSerializer.Serialize(new {version="1.4.4199",campaign}));
            assets.Initialize(directory,rules,testing:true);
        }
        Ticket(stages);
        var ticketPolicy=assets.Campaign()!.Value;
        Assert.Equal(19999,ticketPolicy.Rules.SweepItemId);
        Assert.Throws<InvalidDataException>(()=>Ticket(stages with {SweepItemId=179999}));
        Assert.Throws<InvalidDataException>(()=>Ticket(stages with {SweepItemId=19998}));
        File.WriteAllText(rules,prizes);
        Assert.Throws<InvalidDataException>(()=>new AssetCatalog(db).Initialize(null));
        var restarted=new AssetCatalog(db);
        restarted.Initialize(null,testing:true);
        Assert.Equal(revision,restarted.ContentRevision);
        Assert.Equal(ticketPolicy.Rules.SweepRevision,restarted.Campaign()!.Value.Rules.SweepRevision);
        Assert.Equal(19999,restarted.Campaign()!.Value.Rules.SweepItemId);
        foreach (var invalid in new[]{config.Replace("roster","unknown"),config.Replace("0.9","0"),
            config.Replace("hero_1","../hero"),config.Replace("motionSha256\":\"a","motionSha256\":\""),
            config.Replace("detail","bag"),config.Replace("\"scale\":1.1","\"crop\":[1,2,3,4]"),
            config.Replace("\"equipType\":2","\"equipType\":2,\"motionKey\":\"extra\""),
            config.Replace("0,1,80,79","0,1,80,80"),config.Replace("0.5,1","0.5,2"),
            config.Replace("0.5,1","0.5"),config.Replace("fit","skew"),config.Replace("0.9","true")})
        {
            File.WriteAllText(pack,invalid);
            Assert.Throws<InvalidDataException>(()=>assets.Initialize(directory,rules,pack,true));
            var reread=new AssetCatalog(db);
            reread.Initialize(null,testing:true);
            Assert.Equal(revision,reread.ContentRevision);
        }
        foreach (var invalid in new[]{config.Replace("19999","10010"),config.Replace("test.item","test.gear"),
            config.Replace("900001","500"),config.Replace("ArmSmall/gear","../gear"),config.Replace("179999","179998")})
        {
            File.WriteAllText(pack,invalid);
            Assert.Throws<InvalidDataException>(()=>assets.Initialize(directory,rules,pack,true));
        }
        File.WriteAllText(pack,config.Replace("Armor","Other"));
        File.WriteAllText(rules,prizes.Replace("\"prototypeId\":900001","\"prototypeId\":500"));
        Assert.Throws<InvalidDataException>(()=>assets.Initialize(directory,rules,pack,true));
        restarted.Initialize(null,testing:true);
        Assert.Equal(revision,restarted.ContentRevision);
        using var check=db.Open();
        using var motion=Command(check,null,"""
            SELECT json_extract(definition_json,'$.motionKey'),json_extract(definition_json,'$.modelDisplay.detail.scale')
            FROM content_templates WHERE revision_id=$revision AND kind='hero'
            """,("$revision",revision));
        using (var saved=motion.ExecuteReader())
        {
            Assert.True(saved.Read());
            Assert.Equal("hero_1",saved.GetString(0));
            Assert.Equal(1.1,saved.GetDouble(1));
        }
        using var count=Command(check,null,"SELECT count(*) FROM content_templates");
        Assert.Equal(3L,count.ExecuteScalar());
    }

    private static LevelRules PlayerCurve() => new([10000,0,30],new(),new(){[1]=2},
        new(){[2]=[0,20,35,45]}) { PlayerLevelLimit=4 };

    [Fact]
    public void MainHeroCampaignExpMatchesCopyProxyAndHeroInfo()
    {
        using var fixture=System.Text.Json.JsonDocument.Parse(
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var rows=fixture.RootElement.GetProperty("playerProgress");
        Assert.Equal(42,rows.GetArrayLength());
        var rules=PlayerCurve();
        foreach (var row in rows.EnumerateArray())
        {
            var v=row.EnumerateArray().Select(n=>n.GetInt32()).ToArray();
            Assert.Equal(new MainHeroProgress(v[3],v[4],v[4]-v[1]),
                HeroProgression.CampaignExp(rules,1,v[0],v[1],v[2]));
        }
        Reject("player_curve_unverified",()=>HeroProgression.CampaignExp(rules,9,1,0,22));
        Reject("player_curve_unverified",()=>HeroProgression.CampaignExp(rules with {PlayerLevelLimit=5},1,1,0,22));
        Reject("player_curve_unverified",()=>HeroProgression.CampaignExp(rules with {PlayerLevelLimit=null},1,1,0,22));
        Reject("player_exp_mismatch",()=>HeroProgression.CampaignExp(rules,1,2,19,22));
        Reject("player_exp_mismatch",()=>HeroProgression.CampaignExp(rules,1,2,55,22));
        Assert.Equal(new MainHeroProgress(4,100,80),HeroProgression.CampaignExp(rules,1,2,20,int.MaxValue));
    }

    [Fact]
    public void PlayerExpSurvivesInt32BoundaryAndSqliteReopen()
    {
        // Technical boundary fixture, not a substitute for a production curve.
        var rules=PlayerCurve() with { Curves=new(){[2]=[0,20,int.MaxValue,80]} };
        long cap=20L+int.MaxValue+80;
        var atCap=HeroProgression.CampaignExp(rules,1,2,20,int.MaxValue);
        Assert.Equal(new MainHeroProgress(4,cap,cap-20),atCap);
        Assert.Equal(new MainHeroProgress(4,cap,0),HeroProgression.CampaignExp(rules,1,4,cap,1));
        Assert.Equal(new MainHeroProgress(3,cap-80,2),HeroProgression.CampaignExp(rules,1,2,cap-82,1));
        Reject("player_exp_mismatch",()=>HeroProgression.CampaignExp(rules,1,4,cap+1,0));
        using (var db=database.Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                UPDATE characters SET level=4,exp=$exp WHERE id=$id;
                UPDATE hero_instances SET level=4,exp=$exp WHERE character_id=$id AND is_main=1;
                """,("$id",id),("$exp",cap));
            tx.Commit();
        }
        var profile=new SqliteCharacterRepository(new SqliteDatabase(path)).Read(account)!;
        Assert.Equal(cap,profile.Exp);
        var json=System.Text.Json.JsonSerializer.Serialize(profile,System.Text.Json.JsonSerializerOptions.Web);
        using var document=System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(cap,document.RootElement.GetProperty("exp").GetInt64());
        Assert.Equal(atCap,System.Text.Json.JsonSerializer.Deserialize<MainHeroProgress>(
            System.Text.Json.JsonSerializer.Serialize(atCap)));
    }

    [Fact]
    public async Task CampaignExpIsAtomicAcrossMainHeroProfileQuotaAndRetry()
    {
        var clock=new GameClock(1000);
        var assets=new SqliteAssetRepository(database,clock);
        CampaignService Service()=>new(new SqliteCampaignReader(database,clock),catalog,assets,
            new ConfigCatalog(path+".catalog.sqlite3"));
        var rules=new CampaignRules([
            new(1000,1,0,null,null,[new(101,1)]),
            new(1001,1,1,null,null,[new(102,5,MaxStars:3,WinCost:5,NormalPlayerReward:22),
                new(103,1,MaxStars:3,WinCost:5)]),
            new(2001,2,32,null,null,[new(104,1)])],null);
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO campaign_rules VALUES($r,$rules);
                INSERT INTO hero_level_rules VALUES($r,$levels);
                INSERT INTO active_config VALUES('campaign',$r),('hero_exp',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)),
                ("$levels",System.Text.Json.JsonSerializer.Serialize(PlayerCurve())));
            tx.Commit();
        }
        var hero=Assert.Single(profiles.ReadRoster(account).Heroes).Id;
        var board=formation.PlaceStarter(account,1,1);
        Change($"""
            UPDATE campaign_state SET catalog_revision='{Revision}' WHERE character_id=$id;
            INSERT INTO campaign_chapters VALUES($id,1001,0);
            INSERT INTO campaign_attempts VALUES($id,1001,102,0,0,2000),($id,1001,103,0,0,2000);
            INSERT INTO hero_instances(character_id,template_id,prototype_id,is_main) VALUES($id,555,554,0);
            """);
        var battle=new ResolvedVictory(Guid.NewGuid(),id,board.Revision,Revision,1001,102,
            [hero,0,0,0,0,0],2,0,LevelRevision:Revision);
        VictoryReceipt Post(ResolvedVictory r)=>Service().SettleVictory(account,r,
            new([hero],0,0,2,10,false,false,0,0),"synthetic normal victory"u8);
        void Check(int level,int total,int count)
        {
            var profile=profiles.Read(account)!;
            var owned=assets.ReadLevelInputs(account,hero);
            Assert.Equal((level,total,board.Revision+count,100L-count*5),
                (profile.Level,profile.Exp,profile.Revision,profile.Execution));
            Assert.Equal((level,(long)total),(owned.Level,owned.TotalExp));
            var stage=Service().Read(account).Chapters.Single(c=>c.Id==1001).Stages[0];
            Assert.Equal(5-count,stage.Remaining);
            Assert.Equal((level*22).ToString(),stage.Quote!.PlayerExp);
            Assert.Equal(count,Service().History(account,102).Length);
            Assert.Equal(1,profiles.ReadRoster(account).Heroes.Single(h=>!h.IsMain).Level);
            Assert.Equal(0,profiles.Read(other)!.Exp);
        }
        Reject("level_catalog_changed",()=>Post(battle with {LevelRevision=null}));
        Reject("level_catalog_changed",()=>Post(battle with {LevelRevision=new string('f',64)}));
        Change("UPDATE hero_instances SET exp=1 WHERE character_id=$id AND is_main=1");
        Reject("main_hero_mismatch",()=>Post(battle));
        Change("""
            UPDATE hero_instances SET exp=0 WHERE character_id=$id AND is_main=1;
            CREATE TRIGGER reject_test_receipt BEFORE INSERT ON asset_receipts
            BEGIN SELECT RAISE(ABORT,'rollback_test'); END;
            """);
        var failure=Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>Post(battle));
        Assert.Contains("rollback_test",failure.Message);
        Change("DROP TRIGGER reject_test_receipt");
        Check(1,0,0);
        var wins=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Post(battle))));
        Assert.All(wins,w=>Assert.Equal(new MainHeroProgress(2,22,22),w.Progress));
        Check(2,22,1);
        ResolvedVictory Next(int count)=>battle with {BattleId=Guid.NewGuid(),Revision=board.Revision+count};
        Reject("player_reward_unverified",()=>Post(Next(1) with {StageId=103}));
        Assert.Equal(new MainHeroProgress(3,66,44),Post(Next(1)).Progress);
        Check(3,66,2);
        Assert.Equal(new MainHeroProgress(4,100,34),Post(Next(2)).Progress);
        Assert.Equal(new MainHeroProgress(4,100,0),Post(Next(3)).Progress);
        CharacterMigration.Apply(database);
        Assert.Equal(wins[0],Post(battle));
        Reject("request_conflict",()=>Post(battle with {LevelRevision=null}));
        Check(4,100,4);
        Assert.Equal([0,34,44,22],Service().History(account,102).Select(v=>v.Progress!.AppliedExp));
        Assert.Empty(Service().History(other,102));
    }

    [Fact]
    public async Task CampaignVictoryOwnsFormationQuotaEnergyAndBestStars()
    {
        var clock=new GameClock(1000);
        CampaignService Service()=>new(new SqliteCampaignReader(database,clock),catalog,
            new SqliteAssetRepository(database,clock),new ConfigCatalog(path+".catalog.sqlite3"));
        var rules=new CampaignRules([
            new(1000,1,0,null,null,[new(100001,1)]),
            new(1001,1,1,null,null,[new(102,3,MaxStars:3,WinCost:5,NormalPlayerReward:0),new(103,1,MaxStars:3,WinCost:10,NormalPlayerReward:0)],
                Scores:[2,4,5]),
            new(2001,2,1,null,[1001],[new(104,3,MaxStars:3,WinCost:4,NormalPlayerReward:0)],Scores:[1,3])],null);
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO campaign_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('campaign',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        // Only quota and chapter membership are seeded. No wins, stars or stage clears.
        Change($"""
            UPDATE campaign_state SET catalog_revision='{Revision}' WHERE character_id=$id;
            INSERT INTO campaign_chapters VALUES($id,1001,0),($id,2001,0);
            INSERT INTO campaign_attempts VALUES($id,1001,102,0,0,2000),($id,1001,103,0,0,2000),
                ($id,2001,104,0,0,2000);
            """);
        var service=Service();
        long hero=Assert.Single(profiles.ReadRoster(account).Heroes).Id;
        var board=formation.PlaceStarter(account,1,1);
        var report=new ResolvedVictory(Guid.NewGuid(),id,board.Revision,Revision,1001,102,[hero,0,0,0,0,0],2,0);
        var terminal=new CampaignEnd([hero],0,0,3,10,false,false,0,0);
        VictoryReceipt Post(ResolvedVictory r)=>Service().SettleVictory(account,r,terminal,"synthetic outcome"u8);
        void Check(string reason,CampaignEnd end)=>Reject(reason,()=>service.SettleVictory(account,report,end,"synthetic outcome"u8));
        Check("battle_lost",terminal with {ActiveHeroes=[],ActiveEnemies=1});
        Check("battle_lost",terminal with {ActiveEnemies=1,Round=10,NewRound=true});
        Check("battle_not_finished",terminal with {HasNextWave=true});
        Check("battle_not_finished",terminal with {ActiveEnemies=1});
        Check("invalid_wave",terminal with {Condition=2,Parameter=1});
        Check("invalid_active_roles",terminal with {ActiveHeroes=[hero,hero]});
        Check("invalid_active_roles",terminal with {ActiveHeroes=[hero+1]});
        Check("hp_condition_unverified",terminal with {Condition=4,Parameter=5000});
        Assert.Empty(service.History(account,102));
        Reject("battle_owner_mismatch",()=>Post(report with {CharacterId=id+1}));
        Reject("formation_changed",()=>Post(report with {Formation=[hero,hero,0,0,0,0]}));
        Reject("invalid_star_result",()=>Post(report with {Stars=0}));
        Reject("invalid_star_result",()=>Post(report with {EliteBits=2}));
        Reject("tutorial_battle_unverified",()=>Post(report with {StageId=100001}));
        Reject("stage_locked",()=>Post(report with {StageId=103}));
        Reject("stage_locked",()=>Post(report with {ChapterId=2001,StageId=104,Stars=0,EliteBits=1}));
        Reject("catalog_changed",()=>Post(report with {ConfigRevision=new string('f',64)}));
        clock.Now=2000;
        Reject("stage_terms_unverified",()=>Post(report));
        clock.Now=1000;
        Change("UPDATE wallet_balances SET balance=4 WHERE character_id=$id AND currency_id='execution'");
        Reject("insufficient_execution",()=>Post(report));
        Assert.Empty(service.History(account,102));
        Assert.Equal(3,service.Read(account).Chapters[1].Stages[0].Remaining);
        Change("UPDATE wallet_balances SET balance=100 WHERE character_id=$id AND currency_id='execution'");
        var first=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Post(report))));
        Assert.All(first,x=>Assert.Equal(new VictoryReceipt(3,1001,102,1,2,0,2,95),x));
        Reject("request_conflict",()=>service.SettleVictory(account,report,terminal,"different"u8));
        Check("request_conflict",terminal with {Round=4});
        Reject("stale_profile",()=>Post(report with {BattleId=Guid.NewGuid()}));
        var weaker=Post(report with {BattleId=Guid.NewGuid(),Revision=3,Stars=1});
        Assert.Equal(2,weaker.BestStars);
        Assert.Equal(1,weaker.Passed);
        var higher=Post(report with {BattleId=Guid.NewGuid(),Revision=4,Stars=3});
        Assert.Equal(3,higher.BestStars);
        Assert.Equal(0,higher.Remaining);
        Reject("no_attempts",()=>Post(report with {BattleId=Guid.NewGuid(),Revision=5}));
        Post(report with {BattleId=Guid.NewGuid(),Revision=5,StageId=103});
        var cleared=service.Read(account);
        Assert.Equal(5,cleared.Chapters[1].Stars);
        Assert.True(cleared.Chapters[2].Open);
        var elite=report with {BattleId=Guid.NewGuid(),Revision=6,ChapterId=2001,StageId=104,Stars=0,EliteBits=5};
        Reject("elite_progress_unverified",()=>Post(elite));
        Reject("elite_progress_unverified",()=>Post(elite with {ConfirmedElitePassed=2}));
        elite=elite with {ConfirmedElitePassed=1};
        Assert.Equal(2,Post(elite).BestStars);
        Assert.Equal(7,Post(elite with {BattleId=Guid.NewGuid(),Revision=7,EliteBits=3}).BestBits);
        CharacterMigration.Apply(database);
        Assert.Equal(3,Service().Read(account).Chapters[2].Stars);
        Assert.Equal(67,profiles.Read(account)!.Execution);
        Assert.Equal([3,1,2],Service().History(account,102).Select(r=>r.Stars));
        Assert.Empty(service.History(other,102));
        Assert.Equal(first[0],Post(report));
        Assert.All(Service().History(account,102),entry=>Assert.False(entry.HasReplay));
        Reject("replay_unavailable",()=>Service().Replay(account,report.BattleId));
        using var audit=database.Open();
        using var fk=Command(audit,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
    }

    [Fact]
    public async Task CampaignClaimUsesOneReviewedBoxAndRollsBackAllOwnedAssets()
    {
        var clock=new GameClock(1700000000);
        var config=new SqliteDatabase(path+".catalog.sqlite3");
        var unlocks=new ConfigCatalog(path+".catalog.sqlite3");
        CampaignService Service()=>new(new SqliteCampaignReader(database,clock),catalog,
            new SqliteAssetRepository(database,clock),unlocks);
        var rules=new CampaignRules([
            new(1000,1,0,null,null,[new(101,1)]),new(1001,1,1,null,null,[new(102,1)]),
            new(1002,1,1,null,[1001],[new(100206,2,MaxStars:3,WinCost:5,NormalPlayerReward:0)]),new(2001,2,32,null,null,[new(105,2)])],
            [new(3,20001,1)]);
        DirectUseRule[] boxes=[
            new(20001,1,null,true,"fixedUnrestricted",[new(5,555,1,554),new(4,113001,1,InitialLevel:3),
                new(4,50001,5),new(4,20003,2),new(2,0,7)],DailyLimit:1,CampaignChapters:[3]),
            new(20003,1,null,true,"fixedUnrestricted",[new(2,0,3)],DelayDays:1)];
        using (var db=config.Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO campaign_rules VALUES($r,$rules);
                INSERT INTO direct_use_rules VALUES($r,$boxes);
                INSERT INTO active_config VALUES('campaign',$r),('direct_use',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)),
                ("$boxes",System.Text.Json.JsonSerializer.Serialize(boxes)));
            tx.Commit();
        }
        ImportGate(62,null,100206);
        var service=Service();
        formation.PlaceStarter(account,1,1);
        var before=service.Read(account);
        Assert.Null(before.Milestone!.ClaimRevision);
        Change($"""
            UPDATE campaign_state SET catalog_revision='{Revision}' WHERE character_id=$id;
            INSERT INTO campaign_chapters VALUES($id,1000,1),($id,1001,1),($id,1002,0);
            INSERT INTO campaign_attempts VALUES($id,1002,100206,0,0,1700001000);
            """);
        var request=new ClaimCampaign(3,before.Revision,Revision,Guid.NewGuid());
        Reject("campaign_locked",()=>service.Claim(account,request));
        var starter=Assert.Single(profiles.ReadRoster(account).Heroes).Id;
        var win=service.SettleVictory(account,new(Guid.NewGuid(),id,before.Revision,Revision,
            1002,100206,[starter,0,0,0,0,0],2,0),new([starter],1,0,5,5,true,false,2,5),"synthetic final stage"u8);
        before=service.Read(account);
        Assert.Equal(win.Revision,before.Revision);
        Assert.Equal(3,before.Completed);
        request=request with {Revision=win.Revision};
        var unlocked=before.Milestone!;
        Assert.NotNull(unlocked.ClaimRevision);
        Reject("catalog_changed",()=>service.Claim(account,request));
        request=request with {ClaimRevision=unlocked.ClaimRevision!};
        Reject("campaign_locked",()=>service.Claim(other,request with {Revision=service.Read(other).Revision}));
        Reject("capacity_unverified",()=>service.Claim(account,request));
        Limits();
        Change("UPDATE character_bag_limits SET capacity=0 WHERE character_id=$id AND bag='equipment'");
        Reject("bag_full",()=>service.Claim(account,request));
        Assert.Single(profiles.ReadRoster(account).Heroes);
        Assert.Empty(rewards.Inventory(account).Items);
        Assert.Equal(before.Revision,service.Read(account).Revision);
        Assert.Equal(unlocked,service.Read(account).Milestone);
        Change("UPDATE character_bag_limits SET capacity=1 WHERE character_id=$id AND bag='equipment'");
        var receipts=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Service().Claim(account,request))));
        Assert.All(receipts,r=>Assert.Equal(new CampaignReceipt(before.Revision+1,3,20001),r));
        Assert.Equal(receipts[0],Service().Claim(account,request));
        Reject("request_conflict",()=>service.Claim(account,request with {Chapters=4}));
        Reject("campaign_milestone_changed",()=>service.Claim(account,request with {
            RequestId=Guid.NewGuid(),Revision=receipts[0].Revision}));
        Assert.Null(service.Read(account).Milestone);
        Assert.Equal(7,profiles.Read(account)!.Gold);
        Assert.Equal(2,profiles.ReadRoster(account).Heroes.Count);
        Assert.Single(profiles.ReadRoster(other).Heroes);
        Assert.Equal(3,Assert.Single(Inventory.Read(account).Equipment).Level);
        var bag=new ItemBag(new SqliteInventoryReader(database,clock),catalog);
        var nested=Assert.Single(bag.Read(account).Items);
        Assert.Equal(20003,nested.TemplateId);
        Assert.Equal(2,nested.Quantity);
        Assert.Equal(clock.Now,nested.AcquiredAt);
        Assert.Equal("item_delayed",nested.UseBlock);
        Assert.Equal(5,rewards.Inventory(account).Items.Single(i=>i.TemplateId==50001).Quantity);
        clock.Now=nested.UnlockAt!.Value;
        var inventory=new AssetInventory(new SqliteAssetRepository(database,clock),catalog);
        var used=inventory.Use(account,new(20003,1,receipts[0].Revision,Revision,Guid.NewGuid(),LotId:nested.LotId));
        Assert.Equal(1,used.Remaining);
        Assert.Equal(10,profiles.Read(account)!.Gold);
        using var audit=database.Open();
        using var granted=Command(audit,null,"SELECT count(*) FROM reward_grants WHERE source_kind='campaign'");
        Assert.Equal(1L,granted.ExecuteScalar());
        using var fk=Command(audit,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
    }

    [Fact]
    public void CampaignKeepsLegacyDataUnknownAndReadsOnlyOwnedUnexpiredCounters()
    {
        var clock=new GameClock(1000);
        var reader=new SqliteCampaignReader(database,clock);
        var service=new CampaignService(reader,catalog,new SqliteAssetRepository(database),new ConfigCatalog(path+".catalog.sqlite3"));
        Assert.Equal("campaign_unverified",service.Read(account).Status);
        var rules=new CampaignRules([
            new(1000,1,0,null,null,[new(101,3)]),
            new(1001,1,5,100,[1000],[new(102,3),new(103,4,[106])],[1002]),
            new(1002,1,1,null,[1001],[new(104,3)]),
            new(2001,2,1,null,[1001],[new(105,2)]),
            new(2002,2,1,null,null,[new(107,2),new(106,3)])],
            [new(3,10010,1),new(4,10012,2)]);
        CampaignView Read(string user)=>CampaignService.Evaluate(reader.Read(user),(Revision,rules));
        var start=Read(account);
        Assert.True(start.Chapters[0].Stages[0].Open);
        Assert.False(start.Chapters[1].Open);
        Assert.Equal(0,start.Milestone!.Current);
        Assert.Equal(1,start.Milestone.Total);
        var onlyIntro=reader.Read(account) with {CatalogRevision=Revision,Passed=new(){{1000,1}}};
        var fallback=CampaignService.Evaluate(onlyIntro,(Revision,rules));
        Assert.Equal(0,fallback.Completed);
        Assert.Equal(0,fallback.Chapters[0].Passed);
        Assert.False(fallback.Chapters[1].Open);
        Change($"""
            UPDATE campaign_state SET catalog_revision='{Revision}' WHERE character_id=$id;
            INSERT INTO campaign_chapters VALUES($id,1000,1),($id,1001,0);
            INSERT INTO campaign_attempts VALUES($id,1001,102,1,4,1001);
            """);
        Assert.Null(Read(account).Chapters[1].Open);
        Change("UPDATE campaign_state SET peak_force=100 WHERE character_id=$id");
        var side=Read(account).Chapters[1];
        Assert.True(side.Open);
        Assert.True(side.Stages[0].Open);
        Assert.False(side.Stages[1].Open);
        Assert.Equal(2,side.Stages[0].Remaining);
        Assert.Null(Read(other).Chapters[1].Stages[0].Remaining);
        clock.Now=1001;
        Assert.Null(Read(account).Chapters[1].Stages[0].Remaining);
        Change("UPDATE campaign_chapters SET passed=2 WHERE chapter_id=1001 AND character_id=$id");
        var unlocked=Read(account);
        Assert.True(unlocked.Chapters[2].Stages[0].Open);
        Assert.True(unlocked.Chapters[3].Open);
        Assert.False(unlocked.Chapters[4].Stages[0].Open);
        Assert.True(unlocked.Chapters[4].Stages[1].Open);
        Assert.Equal(2,unlocked.Completed);
        Change("INSERT INTO campaign_chapters VALUES($id,1002,1),($id,2001,1)");
        CharacterMigration.Apply(database);
        Assert.Equal(3,Read(account).Completed);
        Assert.Equal(1,Read(account).Milestone!.Current);
        Change("UPDATE campaign_state SET claimed_milestones=1 WHERE character_id=$id");
        Assert.Equal(2,Read(account).Milestone!.Index);
        Assert.Equal("catalog_changed",CampaignService.Evaluate(reader.Read(account),(new string('c',64),rules)).Status);
        Change("UPDATE campaign_chapters SET passed=3 WHERE character_id=$id AND chapter_id=1001");
        Assert.Equal("progress_mismatch",Read(account).Status);
        Change("DELETE FROM campaign_state WHERE character_id<>$id");
        CharacterMigration.Apply(database);
        Assert.Equal("progress_unavailable",Read(other).Status);
        Assert.Empty(Read(other).Chapters);
    }

    [Fact]
    public void FragmentPreviewKeepsExactSetsAndOwnerSpaceSeparateFromTheWrite()
    {
        Change("""
            INSERT INTO inventory_stacks VALUES($id,50001,16),($id,50002,1),
                ($id,3113001,6),($id,10006,9223372036854775807);
            """);
        var before=Inventory.Read(account);
        Assert.Empty(Inventory.Read(other).Fragments);
        Assert.Null(before.Fragments.Single(x=>x.TemplateId==50001).FreeSlots);
        Assert.Null(before.Fragments.Single(x=>x.TemplateId==50002).Sets);
        var item=before.Fragments.Single(x=>x.TemplateId==10006);
        Assert.Null(item.FreeSlots);
        Assert.Equal(long.MaxValue/2,item.Sets);
        var json=System.Text.Json.JsonSerializer.SerializeToElement(item,System.Text.Json.JsonSerializerOptions.Web);
        Assert.Equal("4611686018427387903",json.GetProperty("sets").GetString());
        Limits();
        var view=Inventory.Read(account);
        var soul=view.Fragments.Single(x=>x.TemplateId==50001);
        Assert.Equal(3L,soul.Sets);
        Assert.Equal(2,soul.FreeSlots);
        Assert.Equal(1,view.Fragments.Single(x=>x.Kind=="equipment").FreeSlots);
        var request=new ComposeFragments(50001,2,view.Revision,Revision,Guid.NewGuid());
        Inventory.Compose(account,request);
        var full=Inventory.Read(account);
        Assert.Equal(0,full.Fragments.Single(x=>x.TemplateId==50001).FreeSlots);
        Assert.Equal(1L,full.Fragments.Single(x=>x.TemplateId==50001).Sets);
        Reject("bag_full",()=>Inventory.Compose(account,new(50001,1,full.Revision,Revision,Guid.NewGuid())));
        Assert.Equal(6,Inventory.Read(account).Fragments.Single(x=>x.TemplateId==50001).Quantity);
        Assert.Equal(full.Revision,Inventory.Read(account).Revision);
    }

    [Fact]
    public void BatchLimitMatchesTheQuantitySelector()
    {
        rewards.Grant(id,new("fixture","batch","1"),new([], [new(10006,199998)]));
        Reject("invalid_composition",()=>Inventory.Compose(account,new(10006,100000,1,Revision,Guid.NewGuid())));
        Assert.Equal(199998,Inventory.Compose(account,new(10006,99999,1,Revision,Guid.NewGuid())).Spent);
        Assert.Equal(99999,rewards.Inventory(account).Items.Single().Quantity);
    }

    [Fact]
    public void FragmentStatusTracksDeployedTemplateAndPrototypeOnlyForItsOwner()
    {
        Limits();
        rewards.Grant(id,new("fixture","marker","1"),new([], [new(50001,1),new(50002,1)],
            [new("hero",555,1,556),new("hero",102,1,124)]));
        var heroes=profiles.ReadRoster(account).Heroes.Where(h=>!h.IsMain).ToArray();
        var selected=heroes.Single(h=>h.TemplateId==555);
        var replacement=heroes.Single(h=>h.TemplateId==102);
        rewards.Grant(profiles.Read(other)!.Uid,new("fixture","marker","2"),new([], [new(50002,1)]));
        Assert.All(Inventory.Read(account).Fragments,x=>Assert.False(x.OnFormation));
        var board=formation.PlaceHero(account,2,selected.Id,2);
        var deployed=Inventory.Read(account);
        Assert.Equal(board.Revision,deployed.Revision);
        Assert.Equal(2,deployed.Fragments.Count(x=>x.OnFormation));
        Assert.False(Assert.Single(Inventory.Read(other).Fragments).OnFormation);
        Change("UPDATE characters SET level=30 WHERE id=$id");
        formation.PlaceHero(account,2,replacement.Id,board.Revision,selected.Id);
        Assert.All(Inventory.Read(account).Fragments,x=>Assert.False(x.OnFormation));
    }

    [Fact]
    public void BattleCellsHaveIndependentGatesAndDoNotMoveEquipmentOrMainSlots()
    {
        Limits();
        var config=new FormationPolicyCatalog(new SqliteDatabase(path+".catalog.sqlite3"));
        Assert.Null(formation.ReadSnapshot(account).Formation.Lineup);
        var input=path+".placement.json";
        // Synthetic gates only. The reference current_config projection is incomplete.
        const string schedule="1|3,1|6,10|9,11|2,12|5,13|8";
        var json=File.ReadAllText(path+".json").Replace("\"fields\":{",
            "\"fields\":{\"arrangement\":\""+schedule+"\",\"max_hero\":\"6\",");
        File.WriteAllText(input,json);
        config.Initialize(input);
        var rule=config.BattlePositions()!;
        var discharge=config.Discharge();
        Assert.Throws<InvalidDataException>(()=>config.Initialize(path+".json"));
        Assert.Equal(rule.Revision,config.BattlePositions()!.Revision);
        File.WriteAllText(input,json.Replace("discharge_level_limit","omitted").Replace("10|9","9|9"));
        Assert.Throws<InvalidDataException>(()=>config.Initialize(input));
        Assert.Equal(rule.Revision,config.BattlePositions()!.Revision);
        Assert.Equal(discharge,config.Discharge());
        foreach (var bad in new[]{"1|3","1|3,1|6,10|9,11|2,12|5,13|5","1|3,1|6,10|9,11|2,12|5,13|7"})
        {
            File.WriteAllText(input,json.Replace(schedule,bad));
            Assert.Throws<InvalidDataException>(()=>config.Initialize(input));
            Assert.Equal(rule.Revision,config.BattlePositions()!.Revision);
        }
        var main=profiles.ReadRoster(account).Heroes.Single().Id;
        var foreign=profiles.ReadRoster(other).Heroes.Single().Id;
        var first=new SaveBattleLineup(Guid.NewGuid(),1,rule.Revision,[main,0,0,0,0,0]);
        Reject("starter_required",()=>formation.Arrange(account,first));
        var deployed=formation.PlaceStarter(account,1,1);
        rewards.Grant(id,new("fixture","lineup","1"),new([],[],[new("hero",101,1,123),
            new("hero",102,1,124),new("equipment",113001,1)]));
        var bench=profiles.ReadRoster(account).Heroes.Where(h=>!h.IsMain).ToArray();
        var hero=bench[0].Id;
        var afterGrant=formation.ReadMainSlots(account);
        Assert.Equal(deployed.Revision+1,afterGrant.Revision);
        var board=formation.PlaceHero(account,2,hero,afterGrant.Revision);
        Change($"UPDATE equipment_instances SET hero_id={hero},position=1 WHERE character_id=$id");
        var arm=Inventory.Read(account).Equipment.Single();
        var command=first with {Revision=board.Revision,Heroes=[hero,main,0,0,0,0]};
        Reject("catalog_changed",()=>formation.Arrange(account,command with { ConfigRevision=Revision }));
        Reject("slot_locked",()=>formation.Arrange(account,command with { Heroes=[hero,0,main,0,0,0] }));
        Reject("invalid_lineup",()=>formation.Arrange(account,command with { Heroes=[hero,main] }));
        foreach (long wrong in new[]{0,hero,foreign,bench[1].Id})
            Reject("formation_changed",()=>formation.Arrange(account,command with { Heroes=[hero,wrong,0,0,0,0] }));
        var saved=formation.Arrange(account,command);
        Assert.Equal(board.Revision+1,saved.Revision);
        Assert.Equal(saved,formation.Arrange(account,command));
        Reject("request_conflict",()=>formation.Arrange(account,command with { Heroes=[main,hero,0,0,0,0] }));
        Reject("stale_profile",()=>formation.Arrange(account,command with { RequestId=Guid.NewGuid() }));
        CharacterMigration.Apply(database);
        var restarted=new FormationService(new SqliteCharacterRepository(new SqliteDatabase(path)),config,new SqliteAssetRepository(database));
        var read=restarted.ReadSnapshot(account).Formation;
        Assert.Equal(board.Slots.ToArray(),read.Slots.ToArray());
        Assert.Equal(arm,Inventory.Read(account).Equipment.Single());
        Assert.Equal([3,6,9,2,5,8],read.Lineup!.Cells.Select(c=>c.Position));
        Assert.Equal([hero.ToString(),main.ToString(),null,null,null,null],read.Lineup.Cells.Select(c=>c.HeroId));
        Assert.All(restarted.ReadSnapshot(other).Formation.Lineup!.Cells,cell=>Assert.Null(cell.HeroId));
        var replaced=restarted.PlaceHero(account,2,bench[1].Id,saved.Revision,hero);
        Assert.Null(restarted.ReadSnapshot(account).Formation.Lineup!.Cells[0].HeroId);
        Change("UPDATE characters SET level=30 WHERE id=$id");
        var next=restarted.Arrange(account,command with {RequestId=Guid.NewGuid(),Revision=replaced.Revision,
            Heroes=[0,main,0,bench[1].Id,0,0]});
        restarted.Remove(account,new(2,bench[1].Id,next.Revision,Guid.NewGuid()));
        Assert.Equal([main.ToString()],restarted.ReadSnapshot(account).Formation.Lineup!.Cells
            .Select(c=>c.HeroId).Where(h=>h!=null));
    }

    [Fact]
    public async Task ReplacementReceiptIsAtomicWithSlotsAndEquipment()
    {
        Limits();
        rewards.Grant(id,new("fixture","formation-receipt","1"),new([],[],[new("hero",101,1,123),
            new("hero",102,1,124),new("equipment",113001,1)]));
        var heroes=profiles.ReadRoster(account).Heroes.Where(h=>!h.IsMain).ToArray();
        var board=formation.PlaceHero(account,2,heroes[0].Id,2);
        Change($"""
            UPDATE equipment_instances SET hero_id={heroes[0].Id},position=1 WHERE character_id=$id;
            CREATE TRIGGER reject_formation BEFORE INSERT ON asset_receipts WHEN NEW.operation='formation-place'
            BEGIN SELECT RAISE(ABORT,'formation_rollback'); END;
            """);
        var before=Inventory.Read(account).Equipment.Single();
        MainFormationView Replace()=>formation.PlaceHero(account,2,heroes[1].Id,board.Revision,heroes[0].Id,board.ConfigRevision);
        Assert.Contains("formation_rollback",Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>Replace()).Message);
        Assert.Equal(before,Inventory.Read(account).Equipment.Single());
        Assert.Equal(board.Slots.ToArray(),formation.ReadMainSlots(account).Slots.ToArray());
        Assert.Equal(board.Revision,profiles.Read(account)!.Revision);
        Change("DROP TRIGGER reject_formation");
        var results=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(Replace)));
        Assert.All(results,result=>{
            Assert.Equal(board.Revision+1,result.Revision);
            Assert.Equal(heroes[1].Id,result.Slots[1].HeroId);
            Assert.Equal(board.ConfigRevision,result.ConfigRevision);
        });
        var after=Inventory.Read(account).Equipment.Single();
        Assert.Equal(before.Revision+1,after.Revision);
        Assert.Equal(heroes[1].Id,after.HeroId);
        Reject("stale_profile",()=>formation.PlaceHero(account,2,heroes[1].Id,board.Revision));
        Reject("catalog_changed",()=>formation.PlaceHero(account,2,heroes[1].Id,board.Revision,heroes[0].Id,"old"));
    }

    [Fact]
    public void EquipmentStaysAtItsFormationPositionAcrossReplacementAndSwap()
    {
        Limits();
        rewards.Grant(id,new("fixture","gear","1"),new([],[],[new("hero",101,1,123),
            new("hero",102,1,124),new("equipment",113001,1)]));
        var heroes = profiles.ReadRoster(account).Heroes.Where(h=>!h.IsMain).ToArray();
        var board = formation.PlaceHero(account,2,heroes[0].Id,2);
        Assert.Equal(30,board.DischargeLevel);
        Change($"UPDATE equipment_instances SET hero_id={heroes[0].Id},position=1 WHERE character_id=$id");
        Change("UPDATE characters SET level=30 WHERE id=$id");
        board=formation.PlaceHero(account,2,heroes[1].Id,board.Revision,heroes[0].Id);
        var first=Inventory.Read(account).Equipment.Single();
        Assert.Equal(heroes[1].Id,first.HeroId);
        board=formation.PlaceHero(account,3,heroes[0].Id,board.Revision);
        Change($"INSERT INTO equipment_instances(character_id,template_id,hero_id,position) VALUES($id,113002,{heroes[0].Id},1)");
        var request=new SwapFormationHeroes(2,3,heroes[1].Id,heroes[0].Id,board.Revision);
        var swapped=formation.Swap(account,request);
        Assert.Equal(swapped.Revision,formation.Swap(account,request).Revision);
        var items=Inventory.Read(account).Equipment;
        Assert.Equal(heroes[0].Id,items.Single(x=>x.Id==first.Id).HeroId);
        Assert.Equal(first.Revision+1,items.Single(x=>x.Id==first.Id).Revision);
        Assert.Equal(heroes[1].Id,items.Single(x=>x.Id!=first.Id).HeroId);
    }

    [Fact]
    public void OverflowRestoresIngredients()
    {
        rewards.Grant(id,new("fixture","fail","1"),new([], [new(10006,2),new(10007,long.MaxValue)]));
        Reject("balance_limit",()=>Inventory.Compose(account,new(10006,1,1,Revision,Guid.NewGuid())));
        Assert.Equal(2,Inventory.Read(account).Fragments.Single().Quantity);
        Assert.Equal(1,profiles.Read(account)!.Revision);
    }

    [Fact]
    public void AttributeComponentsRespectLuaOrderingAndPreviewBranches()
    {
        var factors=new HeroFactors(500,[1,4,5,9],new(){[1]=100,[11]=1250,[111]=3,[174]=500,[4]=15},
            new(){[1]=2.5},new(){[1]=4.25},new(){[1]=1},new(){[1]=new(1001,[[1,2],[1,3]]),[2]=new(1002,[[1,50]])});
        var rules=new AttributeRules([2,3,6],new(){[1]=2,[4]=0.5},new(){[500]=factors},
            new(){[113001]=new(new(){[1]=8,[11]=250},new(){[1]=2,[4]=10})});
        var hero=new HeroEntry(1,500,3,false,2){PrototypeId=500,EvolveStep=1};
        var rule=new EvolutionRule(500,2,702,1,10,new(10010,2),null,null,null,500,false,false);
        HeroAttributeView? Project(HeroEntry h, EvolutionRule r) => HeroAttributes.Calculate(h,new(Revision,rules),
            new(Revision,new Dictionary<(int,int),EvolutionRule>{[(500,2)]=r}));
        var view=Project(hero,rule)!;
        Assert.Equal(7,view.Values.Length);
        Assert.Equal(139,view.Values[0].Current);
        Assert.Equal(143.25,view.Values[0].Preview);
        Assert.Equal(2.5,view.Values[0].Growth);
        Assert.Equal(286.078125,view.WeightedRaw,8);
        Assert.Equal(111,Project(hero,rule with {NewTemplateId=500})!.Values[0].Preview);
        Assert.Null(Project(hero,rule with {NewTemplateId=501})!.Values[0].Preview);
        Assert.Null(Project(hero with {Star=1},rule));
        Assert.Null(Project(hero with {PrototypeId=501},rule));
        hero.Arms.Add(new(113001,1,null));
        Assert.Null(Project(hero,rule));
        hero.Arms[0]=new(113001,1,0);
        Assert.Equal(6,rules.Arms![113001].AtLevel(0)![1]);
        Assert.NotNull(Project(hero,rule));
        hero.Arms[0]=new(113001,1,3);
        var equipped=Project(hero,rule)!;
        Assert.Equal("hero_and_arm_base",equipped.Scope);
        Assert.Equal(156,equipped.Values[0].Current);
        Assert.Equal(15,equipped.Values[1].Current);
        rules.Arms[113001]=rules.Arms[113001] with
        {
            StrengthGifts=new(){[3]=new(1001,[[4,2],[4,3]]),[5]=new(1002,[[4,7]])}
        };
        var withGift=Project(hero,rule)!;
        Assert.Equal("hero_arm_and_strength_gifts",withGift.Scope);
        Assert.Equal(20,withGift.Values[1].Current);
        Assert.Equal(equipped.WeightedRaw+2.5,withGift.WeightedRaw,8);
        Assert.False(rules.Arms[113001].AtLevel(3)!.ContainsKey(4));
        hero.Arms[0]=new(113001,1,2);
        Assert.Equal(15,Project(hero,rule)!.Values[1].Current);
        hero.Arms[0]=new(113001,1,5);
        Assert.Equal(27,Project(hero,rule)!.Values[1].Current);
        Assert.Equal(15,Project(hero with {Slot=null},rule)!.Values[1].Current);
        Assert.Equal(139,Project(hero with {Slot=null},rule)!.Values[0].Current);
    }

    [Fact]
    public void MaterialGuideReportsAllOwnedLotsWithoutAuthorizingRestrictedPayments()
    {
        Limits();
        rewards.Grant(id,new("fixture","source","1"),new([],[new(20001,1)],[new("hero",500,1,500)]));
        var hero=profiles.ReadRoster(account).Heroes.Single(h=>!h.IsMain);
        var levels=new LevelRules([10000,1,5],new(){{20001,2},{10012,4},{10014,8},{10015,16}},
            new(){{500,1}},new(){{1,[0,20,16]}})
            {Payments=[new(500,1,0,"single",2,true,new(){[20001]=10})]};
        EvolutionRule[] steps=[new(500,1,701,1,0,new(20001,2),null,null,null,500,false,false)];
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO hero_level_rules VALUES($r,$levels);
                INSERT INTO evolution_rules VALUES($r,$steps);
                INSERT INTO active_config VALUES('hero_exp',$r),('evolution',$r);
                """,("$r",Revision),("$levels",System.Text.Json.JsonSerializer.Serialize(levels)),
                ("$steps",System.Text.Json.JsonSerializer.Serialize(steps)));
            tx.Commit();
        }
        var settle=new RewardSettlement(new SqliteRewardRepository(database));
        foreach (var owner in new[]{id,profiles.Read(other)!.Uid})
            settle.Grant(owner,new("test","material","1"),new([],[new(20001,long.MaxValue,TrackAcquisition:true)]));
        var repo=new SqliteAssetRepository(database);
        var level=new HeroProgression(repo,catalog);
        var evolution=new HeroEvolution(repo,catalog);
        var quote=level.Check(account,hero.Id);
        var exp=quote.Materials.Single(m=>m.TemplateId==20001);
        var progress=Assert.Single(evolution.Quote(account,hero.Id).Materials);
        Assert.Equal(9223372036854775808m,exp.Owned);
        var stock=level.Materials(account,hero.Id);
        Assert.Equal(new MaterialCount(1,exp.Owned),stock.Items[20001]);
        Assert.Equal(new MaterialCount(0,1),stock.Heroes[500]);
        Reject("hero_unavailable",()=>level.Materials(other,hero.Id));
        Reject("invalid_hero",()=>level.Materials(account,0));
        Assert.Equal(exp.Owned,progress.Owned);
        Assert.Equal(1,exp.Quantity);
        Assert.Equal(1,progress.Held);
        Assert.Empty(quote.Offers);
        Reject("item_limit",()=>level.LevelUp(account,new(hero.Id,"single",quote.Revision,Revision,Guid.NewGuid())));
        Reject("insufficient_materials",()=>evolution.Evolve(account,new(hero.Id,701,quote.Revision,Revision,Guid.NewGuid())));
        Assert.Equal(quote.Revision,level.Check(account,hero.Id).Revision);
        Assert.Equal(2,new SqliteInventoryReader(database).Read(account).Items.Count);
    }

    [Fact]
    public void EvolutionProtectsDeployedAndInvestedHeroesAndCommitsOneExactSet()
    {
        Limits();
        Change("UPDATE character_bag_limits SET capacity=12 WHERE character_id=$id AND bag='hero'");
        rewards.Grant(id,new("fixture","evolution","1"),new([new("copper",12)],[new(10010,3),new(10012,1)],
            [new("hero",500,6,500)]));
        var heroes=profiles.ReadRoster(account).Heroes.Where(h=>!h.IsMain).OrderBy(h=>h.Id).ToArray();
        var target=heroes[0].Id;
        var service=new HeroEvolution(new SqliteAssetRepository(database),catalog);
        Reject("hero_unavailable",()=>service.Quote(other,target));
        Reject("evolution_unverified",()=>service.Quote(account,target));
        var rule=new EvolutionRule(500,1,701,1,12,new(10010,2),new(10012,1),new(500,1),501,500,false,false,500);
        void Seed(EvolutionRule r)
        {
            using var config=new SqliteDatabase(path+".catalog.sqlite3").Open();
            using var tx=config.BeginTransaction();
            Execute(config,tx,"""
                INSERT INTO evolution_rules VALUES($r,$json) ON CONFLICT(revision_id) DO UPDATE SET rules_json=$json;
                INSERT OR IGNORE INTO active_config VALUES('evolution',$r);
                """,("$r",Revision),("$json",System.Text.Json.JsonSerializer.Serialize(new[]{r})));
            tx.Commit();
        }
        Seed(rule);
        Assert.Equal("ambiguous_hero_cost",service.Quote(account,target).Reason);
        var board=formation.PlaceHero(account,2,heroes[1].Id,2);
        Change($"UPDATE hero_instances SET star=1 WHERE id={heroes[2].Id}; UPDATE hero_instances SET exp=1 WHERE id={heroes[3].Id}; UPDATE hero_instances SET evolve_step=1 WHERE id={heroes[4].Id}");
        var request=new EvolveHero(target,701,board.Revision,Revision,Guid.NewGuid());
        foreach (var (bad,code) in new[]{(rule with {RequiredLevel=2},"hero_level_required"),
            (rule with {Hero=new(500,2)},"insufficient_heroes"),(rule with {Copper=13},"insufficient_copper"),
            (rule with {Extra=new(10012,2)},"insufficient_materials"),(rule with {AdvancedGate=true},"evolution_gate_unverified")})
        {
            Seed(bad);
            Reject(code,()=>service.Evolve(account,request));
        }
        Seed(rule);
        Reject("stale_profile",()=>service.Evolve(account,request with {Revision=2}));
        Reject("catalog_changed",()=>service.Evolve(account,request with {ConfigRevision=new string('a',64)}));
        Reject("evolution_changed",()=>service.Evolve(account,request with {RuleId=702}));
        var quote=service.Quote(account,target);
        Assert.True(quote.Eligible);
        Assert.Equal(1,quote.Materials.Single(m=>m.Slot==2).Held);
        Assert.Equal(6,quote.Materials.Single(m=>m.Slot==2).Owned);
        Assert.Equal(new MaterialCount(1,6),new SqliteAssetRepository(database).ReadMaterialStock(account,target).Heroes[500]);
        Assert.All(quote.Materials.Where(m=>m.Slot!=2),m=>Assert.Equal(m.Held,m.Owned));
        using (var json=System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(quote,
            System.Text.Json.JsonSerializerOptions.Web)))
        {
            var heroCost=json.RootElement.GetProperty("materials").EnumerateArray()
                .Single(m=>m.GetProperty("slot").GetInt32()==2);
            Assert.Equal("6",heroCost.GetProperty("owned").GetString());
            Assert.Equal("1",heroCost.GetProperty("held").GetString());
        }
        Change("CREATE TRIGGER fail_evolve BEFORE INSERT ON hero_evolutions BEGIN SELECT RAISE(ABORT,'test rollback'); END");
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>service.Evolve(account,request));
        Assert.True(service.Quote(account,target).Eligible);
        Assert.Equal(7,profiles.ReadRoster(account).Heroes.Count);
        Change("DROP TRIGGER fail_evolve");
        var results=Enumerable.Range(0,4).AsParallel().Select(_=>service.Evolve(account,request)).ToArray();
        Assert.All(results,r=>Assert.Equal(heroes[5].Id,Assert.Single(r.ConsumedHeroIds)));
        Assert.Equal(0,profiles.Read(account)!.Copper);
        Assert.Equal(4,profiles.Read(account)!.Revision);
        Assert.Equal(heroes[1].Id,formation.ReadMainSlots(account).Slots[1].HeroId);
        var evolved=profiles.ReadRoster(account).Heroes.Single(x=>x.Id==target);
        Assert.Equal((501,1),(evolved.TemplateId,evolved.EvolveStep));
        Reject("request_conflict",()=>service.Evolve(account,request with {RuleId=702}));
        rewards.Grant(id,new("fixture","evolution","2"),new([],[],[new("hero",500,1,500)]));
        Assert.True(profiles.ReadRoster(account).Heroes.Max(h=>h.Id)>heroes[5].Id);
        using var db=database.Open();
        using var stacks=Command(db,null,"SELECT sum(quantity) FROM inventory_stacks WHERE character_id=$id",("$id",id));
        Assert.Equal(1L,stacks.ExecuteScalar());
        using var fk=Command(db,null,"PRAGMA foreign_key_check");
        Assert.Null(fk.ExecuteScalar());
    }

    [Fact]
    public async Task LevelCarryRequiresReviewedDeltaAndRepricesTheNextLevelAfterRestart()
    {
        Limits();
        rewards.Grant(id,new("fixture","carry","1"),new([],[new(10010,18)],[new("hero",500,1,500)]));
        var hero=profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        var board=formation.PlaceHero(account,2,hero.Id,2);
        var rules=new LevelRules([10000,1,9],new(){{10010,2},{10012,4},{10014,8},{10015,16}},
            new(){{500,1}},new(){{1,[0,20,16,60]}}) {Payments=[
            new(500,1,0,"single",2,true,new(){[10010]=11},GrantedExp:22),
            new(500,2,2,"single",3,true,new(){[10010]=7})]};
        using (var config=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=config.BeginTransaction())
        {
            Execute(config,tx,"""
                INSERT INTO hero_level_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('hero_exp',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        HeroProgression Service()=>new(new SqliteAssetRepository(new SqliteDatabase(path)),catalog);
        var request=new LevelHero(hero.Id,"single",board.Revision,Revision,Guid.NewGuid());
        Assert.Empty(Service().Check(account,hero.Id).Offers); // At cap the carry rule is unknown.
        Reject("level_payment_unavailable",()=>Service().LevelUp(account,request));
        Change("UPDATE characters SET level=3 WHERE id=$id");
        Assert.Equal(22,Assert.Single(Service().Check(account,hero.Id).Offers).GrantedExp);
        var outcomes=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Service().LevelUp(account,request))));
        Assert.All(outcomes,r=>Assert.True(r.NewLevel==2 && r.Exp==22 && r.GrantedExp==22 && r.Revision==4));
        CharacterMigration.Apply(database);
        var next=Service().Check(account,hero.Id);
        Assert.Equal(2,next.CurrentExp);
        Assert.Equal(14,next.ExpNeeded);
        Assert.Equal(7,Assert.Single(next.Offers).ItemCost[10010]);
        var result=Service().LevelUp(account,request with {Revision=next.Revision,RequestId=Guid.NewGuid()});
        Assert.Equal(36,result.Exp);
        Assert.Equal(14,result.GrantedExp);
        Assert.Equal(0,Service().Check(account,hero.Id).Materials.Single(m=>m.TemplateId==10010).Quantity);
        Assert.Equal(3,formation.ReadSnapshot(account).Roster.Heroes.Single(h=>h.Slot==2).Level);
        Assert.Equal(22,Service().LevelUp(account,request).Exp);
        using var db=database.Open();
        using var ledger=Command(db,null,"SELECT sum(new_exp-old_exp) FROM hero_level_changes WHERE hero_id=$hero",("$hero",hero.Id));
        Assert.Equal(36L,ledger.ExecuteScalar());
    }

    [Fact]
    public async Task LevelOptionsBindTheFirstAffordableReviewedCostToTheReceipt()
    {
        Limits();
        rewards.Grant(id,new("fixture","options","1"),new([],[new(10010,10),new(10012,5)],[new("hero",500,1,500)]));
        var hero=profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        var rules=new LevelRules([10000,1,9],new(){{10010,2},{10012,4},{10014,8},{10015,16}},
            new(){{500,1}},new(){{1,[0,20,16]}}) {Payments=[
            new(500,1,0,"auto",2,true,new(){[10010]=10}) {
                AlternativeCosts=[new(){[10010]=2,[10012]=4},new(){[10012]=5}]}]};
        using (var config=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=config.BeginTransaction())
        {
            Execute(config,tx,"""
                INSERT INTO hero_level_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('hero_exp',$r);
                """,("$r",Revision),("$rules",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        HeroProgression Service()=>new(new SqliteAssetRepository(new SqliteDatabase(path)),catalog);
        var quote=Service().Check(account,hero.Id);
        var wire=System.Text.Json.JsonSerializer.SerializeToElement(quote,System.Text.Json.JsonSerializerOptions.Web);
        Assert.Equal(hero.Id.ToString(),wire.GetProperty("heroId").GetString());
        Assert.Equal(500,wire.GetProperty("templateId").GetInt32());
        Assert.Equal(0,Assert.Single(quote.Offers).CostIndex);
        var request=new LevelHero(hero.Id,"auto",quote.Revision,Revision,Guid.NewGuid(),0);
        Reject("level_payment_unavailable",()=>Service().LevelUp(account,request with {CostIndex=null}));
        Reject("level_payment_unavailable",()=>Service().LevelUp(account,request with {CostIndex=1}));
        Reject("invalid_level_request",()=>Service().LevelUp(account,request with {CostIndex=-1}));
        // Simulate a stale quote even if the inventory writer failed to advance revision.
        Change("UPDATE inventory_stacks SET quantity=3 WHERE character_id=$id AND item_template_id=10010");
        Reject("level_payment_unavailable",()=>Service().LevelUp(account,request));
        var option=Assert.Single(Service().Check(account,hero.Id).Offers);
        Assert.Equal(1,option.CostIndex);
        Assert.Equal(2,option.ItemCost[10010]);
        Assert.Equal(4,option.ItemCost[10012]);
        Reject("level_payment_unavailable",()=>Service().LevelUp(account,request with {CostIndex=2}));
        request=request with {CostIndex=1};
        var results=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>Service().LevelUp(account,request))));
        Assert.All(results,result=>Assert.True(result.Exp==20 && result.Revision==quote.Revision+1 &&
            result.ItemCost.SequenceEqual(option.ItemCost)));
        Reject("request_conflict",()=>Service().LevelUp(account,request with {CostIndex=2}));
        CharacterMigration.Apply(database);
        Assert.Equal(20,Service().LevelUp(account,request).Exp);
        var after=Service().Check(account,hero.Id);
        Assert.Equal(2,after.Level);
        Assert.All(after.Materials.Where(m=>m.TemplateId is 10010 or 10012),m=>Assert.Equal(1,m.Quantity));
        var stock=new LevelInputs(1,500,false,1,0,new Dictionary<int,long>{{10012,5}});
        Assert.Equal(2,Assert.Single(HeroProgression.Evaluate(stock,rules).Offers).CostIndex);
        var unpriced=stock with {Quantities=new Dictionary<int,long>{{10014,3}},LotQuantities=new Dictionary<int,decimal>{{10010,10}}};
        Assert.True(HeroProgression.Evaluate(unpriced,rules).Eligible);
        Assert.Empty(HeroProgression.Evaluate(unpriced,rules).Offers);
    }

    [Fact]
    public async Task LevelPaymentIsAtomicOwnedAndReplayableEvenAfterPolicyChange()
    {
        Limits();
        rewards.Grant(id,new("fixture","level","1"),new([],[new(10010,10),new(10012,4)],[new("hero",500,1,500)]));
        var hero=profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        var main=profiles.ReadRoster(account).Heroes.Single(x=>x.IsMain);
        var board=formation.PlaceHero(account,2,hero.Id,2);
        var rules=new LevelRules([10000,1,9],new(){{10010,2},{10012,4},{10014,8},{10015,16}},
            new(){{500,1}},new(){{1,[0,20,16,60]}}) {Payments=[
            new(500,1,0,"single",2,true,new(){[10010]=2,[10012]=4}),
            new(500,1,0,"auto",3,true,new(){[10010]=10,[10012]=4}),
            new(500,2,0,"single",3,true,new(){[10010]=8})]};
        using (var config=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=config.BeginTransaction())
        {
            Execute(config,tx,"""
                INSERT INTO hero_level_rules VALUES($r,$json);
                INSERT INTO active_config VALUES('hero_exp',$r);
                """,("$r",Revision),("$json",System.Text.Json.JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        var service=new HeroProgression(new SqliteAssetRepository(database),catalog);
        var quote=service.Check(account,hero.Id);
        Assert.Equal(board.Revision,quote.Revision);
        Assert.Equal("single",Assert.Single(quote.Offers).Mode);
        var request=new LevelHero(hero.Id,"single",quote.Revision,quote.ConfigRevision!,Guid.NewGuid());
        Reject("hero_unavailable",()=>service.LevelUp(other,request with {Revision=1}));
        Reject("main_hero",()=>service.LevelUp(account,request with {HeroId=main.Id}));
        Reject("catalog_changed",()=>service.LevelUp(account,request with {ConfigRevision=new('c',64)}));
        Reject("level_payment_unavailable",()=>service.LevelUp(account,request with {Mode="auto"}));
        Reject("invalid_level_request",()=>service.LevelUp(account,request with {Mode="bogus"}));
        Change("UPDATE inventory_stacks SET quantity=3 WHERE character_id=$id AND item_template_id=10012");
        Assert.True(service.Check(account,hero.Id).Eligible);
        Reject("level_payment_unavailable",()=>service.LevelUp(account,request));
        Change("UPDATE inventory_stacks SET quantity=4 WHERE character_id=$id AND item_template_id=10012");
        Change("CREATE TRIGGER fail_level BEFORE INSERT ON hero_level_changes BEGIN SELECT RAISE(ABORT,'test rollback'); END");
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(()=>service.LevelUp(account,request));
        Assert.Equal(quote.Materials,service.Check(account,hero.Id).Materials);
        Assert.Equal(1,service.Check(account,hero.Id).Level);
        Change("DROP TRIGGER fail_level");
        var results=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>service.LevelUp(account,request))));
        Assert.All(results,r=>Assert.True(r.NewLevel==2 && r.Exp==20 && r.Revision==4 && r.ItemCost.Count==2));
        Reject("request_conflict",()=>service.LevelUp(account,request with {Mode="auto"}));
        Reject("stale_profile",()=>service.LevelUp(account,request with {RequestId=Guid.NewGuid()}));
        var after=service.Check(account,hero.Id);
        Assert.Equal("level_limit",after.Reason);
        Assert.Equal(8,after.Materials.Single(x=>x.TemplateId==10010).Quantity);
        Assert.Equal(0,after.Materials.Single(x=>x.TemplateId==10012).Quantity);
        Assert.Equal(2,formation.ReadSnapshot(account).Roster.Heroes.Single(x=>x.Slot==2).Level);
        var empty=new AssetCatalog(new SqliteDatabase(path+".empty.sqlite3"));
        empty.Initialize(null);
        var restarted=new HeroProgression(new SqliteAssetRepository(new SqliteDatabase(path)),empty);
        Assert.Equal(4,restarted.LevelUp(account,request).Revision);
        var offline=new HeroProgression(new SqliteAssetRepository(new SqliteDatabase(path)),
            new AssetCatalog(new SqliteDatabase(":memory:")));
        Assert.Equal(4,offline.LevelUp(account,request).Revision);
        Reject("request_conflict",()=>offline.LevelUp(account,request with {Mode="auto"}));
        Reject("stale_profile",()=>offline.LevelUp(account,request with {RequestId=Guid.NewGuid()}));
        Change("UPDATE characters SET level=2 WHERE id=$id");
        var second=service.LevelUp(account,request with {Revision=4,RequestId=Guid.NewGuid()});
        Assert.Equal(36,second.Exp);
        Assert.Equal(3,second.NewLevel);
    }

    [Fact]
    public void LevelCheckUsesCumulativeExpFourMaterialsAndAnOwnedNonMainHero()
    {
        var service = new HeroProgression(new SqliteAssetRepository(database),catalog);
        var main = profiles.ReadRoster(account).Heroes.Single();
        Reject("main_hero",()=>service.Check(account,main.Id));
        Reject("hero_unavailable",()=>service.Check(other,main.Id));
        Limits();
        rewards.Grant(id,new("fixture","exp","1"),new([],[],[new("hero",555,1,554)]));
        var hero = profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        Reject("level_policy_unavailable",()=>service.Check(account,hero.Id));
        var rules = new LevelRules([12500,1,9],new(){{10001,2},{10002,4},{10003,8},{10004,16}},
            new(){{555,1}},new(){{1,[0,20,35,60]}});
        var state = new LevelInputs(3,555,false,2,25,new Dictionary<int,long>{{10001,1},{10002,1},{10003,1},{10004,1}});
        var result = HeroProgression.Evaluate(state,rules);
        Assert.True(result.Eligible);
        Assert.Equal(4,result.Limit);
        Assert.Equal(30,result.ExpNeeded);
        Assert.Equal(5,result.CurrentExp);
        Assert.Equal(35,result.LevelExp);
        Assert.Equal(4,result.Materials.Count);
        var held=HeroProgression.Evaluate(state with {Quantities=new Dictionary<int,long>
            {{10002,9007199254740993L},{10009,500}}},rules);
        Assert.Equal(36028797018963972m,held.ExpHeld);
        Assert.Equal(3,held.Materials.Count(x=>x.Quantity==0));
        Assert.Equal(new LevelMaterial(10002,"item_normal",4,9007199254740993L),
            held.Materials.Single(x=>x.Quantity>0));
        Assert.Contains("\"Quantity\":\"9007199254740993\"",System.Text.Json.JsonSerializer.Serialize(held));
        Assert.Equal(result.Materials,HeroProgression.Evaluate(state with {CharacterLevel=1},rules).Materials);
        Assert.Equal(5,HeroProgression.Evaluate(state with {CharacterLevel=1},rules).CurrentExp);
        Reject("exp_curve_unavailable",()=>HeroProgression.Evaluate(state with {Level=4,CharacterLevel=5},rules));
        Assert.Equal(30m,result.ExpHeld);
        Assert.Equal("level_limit",HeroProgression.Evaluate(state with {CharacterLevel=1},rules).Reason);
        Assert.Equal("item_limit",HeroProgression.Evaluate(state with {TotalExp=24},rules).Reason);
        Reject("hero_exp_inconsistent",()=>HeroProgression.Evaluate(state with {TotalExp=1},rules));
    }

    [Fact]
    public void RemovalPreservesHeroAndChecksLevelSlotOwnershipGearAndReplay()
    {
        Limits();
        rewards.Grant(id,new("fixture","1","1"),new([],[],[new("hero",101,1,123),new("equipment",113001,1)]));
        var hero = profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        var placed = formation.PlaceHero(account,2,hero.Id,2);
        var remove = new RemoveFromFormation(2,hero.Id,placed.Revision,Guid.NewGuid());
        Assert.Equal(30,formation.ReadSnapshot(account).Formation.DischargeLevel);
        Reject("discharge_level_limit",()=>formation.Remove(account,remove));
        Change("UPDATE characters SET level=30 WHERE id=$id");
        Reject("slot_unavailable",()=>formation.Remove(account,remove with { Slot=1 }));
        Reject("formation_changed",()=>formation.Remove(account,remove with { HeroId=hero.Id+100 }));
        Change("UPDATE equipment_instances SET hero_id=(SELECT id FROM hero_instances WHERE character_id=$id AND is_main=0),position=1 WHERE character_id=$id");
        Change("UPDATE character_bag_limits SET capacity=0 WHERE character_id=$id AND bag='equipment'");
        Reject("bag_full",()=>formation.Remove(account,remove));
        Assert.Equal(hero.Id,formation.ReadMainSlots(account).Slots[1].HeroId);
        Assert.Equal(hero.Id,Inventory.Read(account).Equipment.Single().HeroId);
        Change("UPDATE character_bag_limits SET capacity=1 WHERE character_id=$id AND bag='equipment'");
        var result = formation.Remove(account,remove);
        Assert.Equal(result,formation.Remove(account,remove));
        Assert.Equal(4,result.Revision);
        Assert.Null(formation.ReadSnapshot(account).Roster.Heroes.Single(x=>x.Id==hero.Id).Slot);
        var item = Assert.Single(Inventory.Read(account).Equipment);
        Assert.Null(item.HeroId);
        Assert.Null(item.Position);
        Assert.Equal(2,item.Revision);
    }

    [Fact]
    public void EquipmentTransferUnbindsTargetAndChecksBothSlotsAndBagDelta()
    {
        Limits();
        Change("UPDATE character_bag_limits SET capacity=3 WHERE character_id=$id AND bag='equipment'");
        Change("UPDATE characters SET level=7 WHERE id=$id");
        rewards.Grant(id,new("fixture","transfer","1"),new([],[],[new("hero",101,1,123),
            new("hero",102,1,124),new("equipment",113001,3)]));
        var heroes = profiles.ReadRoster(account).Heroes.Where(x=>!x.IsMain).ToArray();
        var board = formation.PlaceHero(account,2,heroes[0].Id,2);
        board = formation.PlaceHero(account,3,heroes[1].Id,board.Revision);
        var gear = Inventory.Read(account).Equipment;
        var store = new SqliteAssetRepository(database);
        var gate = new UnlockRule(3,7,null,null,Revision);
        var types = new Dictionary<int,int>{{113001,2}};
        EquipmentResult Apply(ChangeEquipment command) => store.ChangeGear(account,command,Revision,types,gate);
        var first=Apply(new(gear[0].Id,heroes[0].Id,2,board.Revision,1,true,Guid.NewGuid()));
        var second=Apply(new(gear[1].Id,heroes[1].Id,3,first.Revision,1,true,Guid.NewGuid()));
        Change("UPDATE character_bag_limits SET capacity=1 WHERE character_id=$id AND bag='equipment'");
        var replace=new ChangeEquipment(gear[2].Id,heroes[1].Id,3,second.Revision,1,true,Guid.NewGuid())
            {ReplaceId=gear[1].Id,ReplaceRevision=2};
        Reject("stale_equipment",()=>Apply(replace with {ReplaceRevision=1}));
        Reject("stale_equipment",()=>Apply(replace with {ReplaceId=gear[0].Id}));
        var replaced=Apply(replace);
        Assert.Equal(gear[1].Id,replaced.ReturnedId);
        Assert.Equal(replaced,Apply(replace));
        Reject("request_conflict",()=>Apply(replace with {ReplaceId=null,ReplaceRevision=null}));
        var move = new ChangeEquipment(gear[0].Id,heroes[1].Id,3,replaced.Revision,2,true,Guid.NewGuid())
            {FromSlot=2,ReplaceId=gear[2].Id,ReplaceRevision=2};
        Reject("formation_changed",()=>Apply(move with {FromSlot=4}));
        Reject("bag_full",()=>Apply(move));
        var unchanged=Inventory.Read(account);
        Assert.Equal(replaced.Revision,unchanged.Revision);
        Assert.Equal(heroes[0].Id,unchanged.Equipment[0].HeroId);
        Assert.Equal(heroes[1].Id,unchanged.Equipment[2].HeroId);
        Change("UPDATE character_bag_limits SET capacity=2 WHERE character_id=$id AND bag='equipment'");
        var attempts=Enumerable.Range(0,4).AsParallel().Select(_=>Apply(move)).ToArray();
        Assert.All(attempts,r=>Assert.Equal(attempts[0],r));
        var moved = Inventory.Read(account);
        Assert.Equal(replaced.Revision+1,moved.Revision);
        Assert.Equal(heroes[1].Id,moved.Equipment[0].HeroId);
        Assert.All(moved.Equipment.Skip(1),item=>Assert.Null(item.HeroId));
        Assert.All(moved.Equipment,item=>Assert.Equal(3,item.Revision));
        var back = Apply(new(gear[0].Id,heroes[0].Id,2,moved.Revision,3,true,Guid.NewGuid()){FromSlot=3});
        Assert.Equal(heroes[0].Id,back.HeroId);
        Assert.Null(back.ReturnedId);
    }

    [Fact]
    public void EquipmentRequiresUnlockedFormationOwnerAndAnEmptyMatchingSlot()
    {
        Limits();
        Change("UPDATE character_bag_limits SET capacity=2 WHERE character_id=$id AND bag='equipment'");
        rewards.Grant(id,new("fixture","equipment","1"),new([],[],[new("hero",101,1,123),
            new("equipment",113001,2)]));
        var hero = profiles.ReadRoster(account).Heroes.Single(x=>!x.IsMain);
        var board = formation.PlaceHero(account,2,hero.Id,2);
        var gear = Inventory.Read(account).Equipment;
        var request = new ChangeEquipment(gear[0].Id,hero.Id,2,board.Revision,1,true,Guid.NewGuid());
        var store = new SqliteAssetRepository(database);
        var gate = new UnlockRule(3,7,null,null,Revision);
        var types = new Dictionary<int,int>{{113001,2}};
        EquipmentResult Apply(ChangeEquipment command) => store.ChangeGear(account,command,Revision,types,gate);
        Reject("equipment_locked",()=>Apply(request));
        Change("UPDATE characters SET level=7 WHERE id=$id");
        Reject("equipment_unavailable",()=>Apply(request with { EquipmentId=long.MaxValue }));
        Reject("formation_changed",()=>Apply(request with { Slot=3 }));
        Reject("stale_equipment",()=>Apply(request with { EquipmentRevision=2 }));
        Reject("equipment_not_allowed",()=>store.ChangeGear(account,request,Revision,new Dictionary<int,int>(),gate));
        var equipped = Apply(request);
        Assert.Equal(2,equipped.Position);
        Assert.Equal(equipped,Apply(request));
        Assert.Empty(Inventory.Read(other).Equipment);
        var next = request with {RequestId=Guid.NewGuid(),Revision=equipped.Revision,EquipmentRevision=2};
        Reject("equipment_in_use",()=>Apply(next));
        Reject("equipment_slot_occupied",()=>Apply(next with {EquipmentId=gear[1].Id,EquipmentRevision=1}));
        var removed = Apply(next with {Equip=false});
        Assert.Equal(3,removed.EquipmentRevision);
        Assert.Null(removed.HeroId);
        Assert.All(Inventory.Read(account).Equipment,x=>Assert.Null(x.HeroId));
    }
}
