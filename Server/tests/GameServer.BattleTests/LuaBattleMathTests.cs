using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;
using static TranKyLoanThe.GameServer.Battle.LuaBattleMath;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class LuaBattleMathTests
{
    private static readonly RollRule Rule = new(100,100,0,10000,10000,10000);

    [Fact]
    public void HeroAttackOverridesMatchEveryLuaFlagCombination()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var bytes=new List<byte>();
        for (int mask=0;mask<1024;mask++)
        {
            bool Flag(int bit)=>(mask & (1<<bit))!=0;
            var row=new HeroAttackTemplate{Common=11,Angry=12,AwakeCommon=Flag(4)?13:null,AwakeAngry=Flag(5)?14:null};
            var picked=row.Select(Flag(0),new(Flag(1),Flag(2),Flag(3),Flag(6)?15:null,Flag(7)?16:null,
                Flag(8)?17:null,Flag(9)?18:null));
            bytes.AddRange([checked((byte)picked.Common),checked((byte)picked.Angry),checked((byte)picked.Level)]);
        }
        Assert.Equal(fixture.RootElement.GetProperty("heroAttackChoicesSha256").GetString(),
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes.ToArray())));
    }

    [Fact]
    public void NumericTriggersMatchLuaRollOrderCountersAndQueuesAcrossRounds()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        SkillDefinition Def(int id,int kind,int revive,int motion,int? limit,int? count)=>new() {
            Id=id,Type=3,Initial=[],Growth=[],Before=[],After=[],Phases=[],Children=[],ExecuteCount=count,
            Trigger=new NumericTrigger{Condition=9,DamageType=kind,Revive=revive,Motion=motion,RoundLimit=limit}
        };
        var definitions=new[]{Def(11,1,0,0,1,2),Def(12,101,1,1,null,3),Def(13,5,1,0,0,1),
            Def(14,2,1,0,null,null)}.ToDictionary(d=>d.Id);
        SkillSetup Setup(params int[] ids)=>new(definitions,ids.Select(i=>new SkillInput{Id=i}));
        var a=new TriggerOwner(Setup(11,12,13),12,new Dictionary<int,int>{{5,3000}},new Dictionary<int,int>{{11,1000}});
        var b=new TriggerOwner(Setup(14),6,new Dictionary<int,int>{{1,3500}},new Dictionary<int,int>{{14,6000}});
        var events=fixture.RootElement.GetProperty("triggerEvents");
        Assert.Equal(11,events.GetArrayLength());
        foreach (var row in events.EnumerateArray())
        {
            var p=row.EnumerateArray().Take(7).Select(n=>n.GetInt32()).ToArray();
            var trace=new List<string>();
            int Roll(int min,int max,string tag)
            {
                Assert.Equal((0,10000),(min,max));
                trace.Add(tag);
                return p[4];
            }
            var result=SkillTriggers.Collect([a,b],p[0],p[1],p[2],p[3],
                (_,s)=>s.Id!=p[6],(_,s)=>{trace.Add($"B{s.Id}"); return s.Id!=p[5];},Roll);
            foreach (bool motion in new[]{false,true})
            {
                trace.Add("Q");
                trace.AddRange(result.Where(x=>x.Motion==motion).Select(x=>x.Skill.Id.ToString()));
            }
            foreach (var skill in a.Skills.Triggers.Concat(b.Skills.Triggers))
            {
                var s=skill.Trigger!;
                trace.Add($"{s.Remaining}/{s.LastRound??0}/{s.RoundUses}/{s.AttackRound}");
            }
            Assert.Equal(row[7].GetString(),string.Join(",",trace));
        }
        definitions[11].Trigger=null;
        var unknown=new TriggerOwner(Setup(11),12,a.OpponentSuppression,a.Resistance);
        Assert.Throws<NotSupportedException>(()=>SkillTriggers.Collect([b,unknown],9,5,12,null,
            (_,_)=>true,(_,_)=>true,(_,_,_)=>throw new InvalidOperationException("RNG consumed")));
    }

    [Fact]
    public void SkillFactoryPreservesChildOrderLevelsAndBufferDefaults()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var rows=fixture.RootElement.GetProperty("skillSetup");
        Assert.Equal(16,rows.GetArrayLength());
        SkillDefinition RuleFor(int id,int kind)=>new() {
            Id=id,Type=kind,Initial=[[1,12],[1,18],[2,7]],Growth=[[1,2.5],[2,-1],[1,1]],
            Before=[41,42],After=[43],Children=[12],Phases=[3000,7000]
        };
        foreach (var row in rows.EnumerateArray())
        {
            var values=row.EnumerateArray().Select(v=>v.GetDouble()).ToArray();
            var rules=new Dictionary<int,SkillDefinition>{{11,RuleFor(11,(int)values[0])},{12,RuleFor(12,2)}};
            var setup=new SkillSetup(rules,[new SkillInput {
                Id=11,Level=(int)values[1],Children=[(12,4)],Before=[(41,7)],After=[(44,8)],
                Joint=new Dictionary<int,double>{{1,5}},Damage=new Dictionary<int,double>{{1,-2}}
            }]);
            var a=setup.Ordered[0];
            var b=setup.Ordered[1];
            var c=setup.Ordered[2];
            Assert.Equal([11,12,12],setup.Ordered.Select(s=>s.Id));
            Assert.Equal([41,42,41],a.Before.Select(buff=>buff.Id));
            Assert.Equal([43,44],a.After.Select(buff=>buff.Id));
            Assert.Equal(values[2..],new double[]{a.Attributes[1],a.Attributes[2],a.ExecuteCount,
                a.Before[0].Level,a.Before[2].Level,a.After[0].Level,a.After[1].Level,b.Level,c.Level,
                c.Before[0].Level,setup.Ordered.Count,setup.Triggers.Count,setup.Passives.Count,
                setup.Angry?.Id??0,setup.Common?.Id??0});
        }
        var broken=RuleFor(1,1);
        Assert.Throws<ArgumentException>(()=>new SkillSetup(new Dictionary<int,SkillDefinition>{{1,broken}},
            [new SkillInput{Id=1}]));
        broken.Phases=[5000,4999];
        Assert.Throws<ArgumentException>(()=>broken.Validate());
    }

    [Fact]
    public void WaveBoundariesAndAppraisalMatchOriginalLuaJit()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var rows = fixture.RootElement.GetProperty("endings");
        Assert.Equal(70,rows.GetArrayLength());
        foreach (var row in rows.EnumerateArray())
        {
            var v=row.EnumerateArray().Select(n=>n.GetInt32()).ToArray();
            Assert.Equal(v[11],FightConclusion.Evaluate(v[0],v[1],v[2],v[3],v[4],
                v[5]==1,v[6]==1,v[7],v[8],v[9]==1,v[10]));
        }
    }

    [Fact]
    public void EveryNormalAndEliteStarTransitionMatchesLuaJit()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var rows = fixture.RootElement.GetProperty("chapterStars");
        Assert.Equal(68, rows.GetArrayLength());
        foreach (var row in rows.EnumerateArray())
        {
            var v = row.EnumerateArray().Select(n => n.GetInt32()).ToArray();
            Assert.Equal((v[4],v[5]), ChapterStars.Merge(v[0],v[1],v[2],v[3]));
        }
        Assert.Throws<ArgumentException>(() => ChapterStars.Merge(2,1,0,2));
        Assert.Throws<ArgumentException>(() => ChapterStars.Merge(1,1,1,2));
    }

    [Fact]
    public void VerifiedBranchesMatchOriginalLuaJitValuesAndRollTags()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var root = fixture.RootElement;
        Assert.Equal("synthetic_inputs_original_luajit_outputs",root.GetProperty("data_kind").GetString());
        foreach (var input in root.GetProperty("cases").EnumerateArray())
        {
            var name = input.GetProperty("name").GetString();
            var a = ReadAttributes(input.GetProperty("attacker"));
            var t = ReadAttributes(input.GetProperty("target"));
            var s = ReadAttributes(input.GetProperty("skill"));
            double value = input.GetProperty("baseValue").GetDouble();
            bool skip = input.GetProperty("skip").GetBoolean();
            var rolls = new Queue<int>(input.GetProperty("rolls").EnumerateArray().Select(x => x.GetInt32()));
            var tags = new List<string>();

            int Roll(int minimum, int maximum, string tag)
            {
                Assert.Equal((0,10000),(minimum,maximum));
                tags.Add(tag);
                return rolls.Dequeue();
            }

            object actual = input.GetProperty("kind").GetString() switch
            {
                "Hit" => Hit(a,t,s,skip,Rule,Roll),
                "Critical" => Critical(a,t,s,skip,Rule,Roll),
                "Parry" => Parry(a,t,s,skip,Rule,Roll),
                "SkillHeal" => SkillHeal(value,a,t),
                "BuffHeal" => BuffHeal(value,a,t),
                "AttackerPower" => AttackerPower(a,s),
                "TargetPower" => TargetPower(t,s),
                "KillPower" => KillPower(a,s),
                "PhysicalDamage" => PhysicalDamage(value,a,t,1,1),
                "SpellDamage" => SpellDamage(value,a,t,1,1),
                _ => throw new InvalidOperationException($"Unknown fixture {name}")
            };
            var expected = input.GetProperty("expected");
            Assert.True(actual is bool result ? result == expected.GetBoolean() : (double)actual == expected.GetDouble(),
                $"{name}: expected {expected}, observed {actual}");
            Assert.Empty(rolls);
            Assert.Equal(input.GetProperty("tags").EnumerateArray().Select(x => x.GetString()), tags);
        }

        var power = root.GetProperty("power");
        var terms = power.GetProperty("terms").EnumerateArray().Select(x => (x[0].GetDouble(), x[1].GetDouble()));
        Assert.Equal(power.GetProperty("expected").GetDouble(), CombatPower(terms));
    }

    private static LuaBattleMath.Attribute ReadAttributes(JsonElement attrs)
    {
        var values = JsonSerializer.Deserialize<Dictionary<int,double>>(attrs.GetRawText())!;
        return key => values.GetValueOrDefault(key);
    }
}
