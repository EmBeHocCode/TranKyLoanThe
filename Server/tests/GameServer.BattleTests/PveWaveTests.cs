using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class PveWaveTests
{
    private static RoleHealth[] Team(TargetRule? target=null)
    {
        var definitions=new[]
        {
            new SkillDefinition{Id=11,Type=1,Channel=1,RageCost=100,Before=[],After=[],Initial=[],Growth=[],Phases=[],Children=[]},
            new SkillDefinition{Id=12,Type=2,Before=[],After=[],Initial=[],Growth=[],Phases=[],Children=[]}
        }.ToDictionary(s=>s.Id);
        foreach (var definition in definitions.Values) definition.Target=target;
        var shields=new[]{new TeamShield(0),new TeamShield(0)};
        return Enumerable.Range(1,4).Select(id=>
        {
            var skills=new SkillSetup(definitions,[new SkillInput{Id=11},new SkillInput{Id=12}]);
            int pos=target==null ? id : new[]{6,12,8,13}[id-1];
            var role=new RoundRole(id,pos,id>2,skills,new CombatRestrictions(),id%2==1 ? 100 : 0,100,null,
                false,key=>(pos*key+7)%17);
            return new RoleHealth(role,shields[id>2 ? 1 : 0],100,100,0,0);
        }).ToArray();
    }

    private static RoleHealth[] CalculatedTeam(int channel,int count)
    {
        var shields=new[]{new TeamShield(0),new TeamShield(0)};
        return Enumerable.Range(1,4).Select(id=>
        {
            var selector=new TargetRule{Id=102,Type=1,Area=3,RemoveCaster=0,Special=7,Number=count,Range=[]};
            SkillDefinition Skill(int type)=>new()
            {
                Id=10+type,Type=type,Target=selector,Channel=channel,RageCost=type==1 ? 100 : null,
                Before=[],After=[],Growth=[],Phases=[],Children=[],
                Initial=[[1,type==1 ? 56 : 37],[10,67],[11,35],[13,10000],[14,15],[16,10000],[21,2500],[22,15000]],
                Attack=new DirectAttack{DamageType=1,SkipCrit=0,SkipParry=0,SkipDodge=0,Special=id%2==0 ? 1 : 0,
                    ReplaceBase=channel==2 && type==2 ? 1 : 0}
            };
            var skills=new SkillSetup(new[]{Skill(1),Skill(2)}.ToDictionary(s=>s.Id),[new SkillInput{Id=11},new SkillInput{Id=12}]);
            double Stat(int k)=>k switch {7=>id*20,8=>100-id*20,109=>27,42=>5000,40=>3300,35=>30,36=>33,37=>25,_=>0};
            var unit=new AttackUnit(Stat,id,false,false,10000,0,0,id%2+1,2700,900);
            var role=new RoundRole(id,new[]{6,12,8,13}[id-1],id>2,skills,new CombatRestrictions(),id%2==1 ? 100 : 0,100,null,unit);
            return new RoleHealth(role,shields[id>2 ? 1 : 0],100,100,0,0);
        }).ToArray();
    }

    [Fact]
    public void CalculatedCastsMatchLuaThroughDeathDrainAndRage()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("calculatedWaves");
        Assert.Equal(36,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            var roles=CalculatedTeam(row[1].GetInt32(),row[2].GetInt32());
            var random=new BattleRandom([row[3].GetUInt32()],1);
            var config=PveAttackTests.Config();
            var wave=new PveWave(roles,row[0].GetInt32(),3,false,true,random,config);
            config.Critical[0]=0; // no hot replacement inside a running wave
            var trace=new List<string>();
            while (wave.Next() is { } turn)
            {
                string target="0";
                if (turn.CanAct)
                {
                    var result=wave.ResolveDirect();
                    Assert.True(result.Fired);
                    target=string.Join("+",result.Hits.Select(h=>$"{h.Id}~{h.Reaction.Flags}~{h.Reaction.Cure-h.Reaction.Damage}"));
                }
                double Total(bool enemy)=>roles.Where(r=>r.Role.Enemy==enemy).Sum(r=>r.Current);
                trace.Add($"{wave.Round}:{turn.Actor.Id}:{turn.Skill.Id}:{turn.AttackIndex}:{target}:"+
                    $"{turn.Actor.Power}:{Total(false)}:{Total(true)}"+string.Concat(roles.Select(r=>$":{r.Current}:{r.Role.Power}")));
                Assert.True(trace.Count<50);
            }
            var draws=string.Concat(random.Trace.Select(d=>$"/{d.Tag}:{d.Value}"));
            Assert.Equal(row[4].GetString(),string.Join(",",trace)+"/"+wave.Result+draws);
        }
    }

    [Fact]
    public void DirectModeRejectsMissingDataRevivalAndInjectedDeltas()
    {
        var random=new BattleRandom([0],1);
        var rules=PveAttackTests.Config();
        Assert.Throws<NotSupportedException>(()=>new PveWave(Team(),1,3,false,true,random,rules));
        Assert.Throws<NotSupportedException>(()=>new PveWave(CalculatedTeam(4,1),1,3,false,true,random,rules));
        Assert.Empty(random.Trace);
        var roles=CalculatedTeam(1,2);
        var wave=new PveWave(roles,1,3,false,true,random,rules);
        var turn=wave.Next()!.Value;
        int draws=random.Trace.Count;
        Assert.Throws<InvalidOperationException>(()=>wave.Resolve([(3,-100),(4,-100)],null));
        Assert.Equal(draws,random.Trace.Count);
        Assert.Equal(100,turn.Actor.Power);
        turn.Actor.Restrictions.Apply(1,0,1,0,0);
        Assert.False(wave.ResolveDirect().Fired);
        Assert.Equal(100,turn.Actor.Power);
        Assert.Equal(draws,random.Trace.Count);
        Assert.Throws<InvalidOperationException>(()=>wave.ResolveDirect());
    }

    [Fact]
    public void SelectedTargetsFollowLiveHpPowerGridAndSeedAcrossDeaths()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("directWaves");
        Assert.Equal(46,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            var rule=new TargetRule{Id=102,Type=1,Area=3,RemoveCaster=0,Special=row[1].GetInt32(),Number=1,Range=[]};
            var roles=Team(rule);
            var random=new BattleRandom([row[2].GetUInt32()],1);
            var wave=new PveWave(roles,row[0].GetInt32(),3,false,true,random);
            var trace=new List<string>();
            while (wave.Next() is { } turn)
            {
                int target=0;
                if (turn.CanAct)
                {
                    target=Assert.Single(wave.SelectedTargets!);
                    var result=wave.Resolve([(target,-55)],null);
                    Assert.Equal(target,Assert.Single(result.Hits).Id);
                }
                Assert.Null(wave.SelectedTargets);
                double Total(bool enemy)=>roles.Where(r=>r.Role.Enemy==enemy).Sum(r=>r.Current);
                trace.Add($"{wave.Round}:{turn.Actor.Id}:{turn.Skill.Id}:{turn.AttackIndex}:{target}:"+
                    $"{turn.Actor.Power}:{Total(false)}:{Total(true)}");
                Assert.True(trace.Count<50);
            }
            var draws=string.Concat(random.Trace.Select(d=>$"/{d.Tag}:{d.Value}"));
            Assert.Equal(row[3].GetString(),string.Join(",",trace)+"/"+wave.Result+draws);
        }
    }

    [Fact]
    public void BoundSelectorsRejectRetargetingAndDoNotRerollAfterInvalidInput()
    {
        var rule=new TargetRule{Id=102,Type=1,Area=3,RemoveCaster=0,Special=7,Number=1,Range=[]};
        var roles=Team(rule);
        var random=new BattleRandom([1],1);
        Assert.Throws<ArgumentException>(()=>new PveWave(roles,1,3,false,true));
        Assert.Throws<ArgumentException>(()=>new PveWave(Team(),1,3,false,true,random));
        var wave=new PveWave(roles,1,3,false,true,random);
        rule.Number=2;
        var turn=wave.Next()!.Value;
        int chosen=Assert.Single(wave.SelectedTargets!);
        Assert.Throws<ArgumentException>(()=>wave.Resolve([(chosen==3 ? 4 : 3,-80)],null));
        Assert.Throws<ArgumentException>(()=>wave.Resolve([],null));
        Assert.Throws<InvalidOperationException>(()=>wave.Next());
        Assert.Equal(100,turn.Actor.Power);
        Assert.Equal(chosen,Assert.Single(wave.SelectedTargets!));
        Assert.True(wave.Resolve([(chosen,null)],null).Fired);
        Assert.Single(random.Trace);
        Assert.Equal(0,turn.Actor.Power);
        Assert.Equal(100,wave.HealthPercent(true));
        var multi=new PveWave(Team(rule),1,3,false,true,random);
        multi.Next();
        Assert.Equal([3,4],multi.SelectedTargets);
        Assert.Throws<ArgumentException>(()=>multi.Resolve([(4,-50),(3,-40)],null));
        Assert.Equal(2,multi.Resolve([(3,-40),(4,-50)],null).Hits.Length);
        Assert.Single(random.Trace);
    }

    [Fact]
    public void OrdinaryWavesMatchLuaWhenFedTheSameSyntheticReactions()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("pveWaves");
        Assert.Equal(48,cases.GetArrayLength());
        var outcomes=new HashSet<int>();
        foreach (var row in cases.EnumerateArray())
        {
            var roles=Team();
            var wave=new PveWave(roles,row[0].GetInt32(),row[2].GetInt32(),row[3].GetInt32()==1,row[1].GetInt32()==1);
            var trace=new List<string>();
            while (wave.Next() is { } action)
            {
                int target=0;
                if (action.CanAct)
                {
                    // Synthetic target and resolved damage only. The Lua driver uses identical inputs.
                    target=roles.First(r=>!r.Role.Dead && r.Role.Enemy!=action.Actor.Enemy).Role.Id;
                    var cast=wave.Resolve([(target,-row[4].GetInt32())],null);
                    Assert.True(cast.Fired);
                    Assert.Equal(target,Assert.Single(cast.Hits).Id);
                }
                double Total(bool enemy)=>roles.Where(r=>r.Role.Enemy==enemy).Sum(r=>r.Current);
                Assert.Equal(Total(true)/200*100,wave.HealthPercent(true));
                Assert.Equal(Total(false)/200*100,wave.HealthPercent(false));
                trace.Add($"{wave.Round}:{action.Actor.Id}:{action.Skill.Id}:{action.AttackIndex}:{target}:"+
                    $"{action.Actor.Power}:{Total(false)}:{Total(true)}");
                Assert.True(trace.Count<50);
            }
            Assert.Equal(row[5].GetString(),string.Join(",",trace)+"/"+wave.Result);
            outcomes.Add(wave.Result);
            Assert.False(wave.AwaitingCast);
            Assert.Null(wave.Next());
        }
        Assert.Equal([FightConclusion.NextWave,FightConclusion.Loss,FightConclusion.Win],outcomes.Order());
    }

    [Fact]
    public void ValidateAllReactionsBeforeSpendingOrDamaging()
    {
        var roles=Team();
        var wave=new PveWave(roles,1,3,false,true);
        Assert.Throws<InvalidOperationException>(()=>wave.Resolve([],null));
        var action=wave.Next()!.Value;
        Assert.True(action.CanAct);
        Assert.True(wave.AwaitingCast);
        Assert.Throws<InvalidOperationException>(()=>wave.Next());
        Assert.Throws<ArgumentException>(()=>wave.Resolve([(3,-120),(3,10)],null));
        Assert.Throws<ArgumentException>(()=>wave.Resolve([(3,-120),(99,-10)],null));
        Assert.Throws<ArgumentException>(()=>wave.Resolve([(3,-120),(4,double.NaN)],null));
        Assert.Throws<ArgumentException>(()=>wave.Resolve([(3,-120)],-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>roles[3].DamageLimit=-1);
        Assert.Throws<ArgumentOutOfRangeException>(()=>roles[3].HealLimit=double.PositiveInfinity);
        Assert.Equal(100,action.Actor.Power);
        Assert.Equal(100,wave.HealthPercent(true));
        var result=wave.Resolve([(3,-120),(4,null)],null);
        Assert.True(result.Fired);
        Assert.Equal(-100,result.PowerDelta);
        Assert.Equal((3,-120d,-100d,true),Assert.Single(result.Hits));
        Assert.Equal(50,wave.HealthPercent(true));
        Assert.Equal(FightConclusion.Fighting,wave.Result);
        Assert.Throws<InvalidOperationException>(()=>wave.Resolve([(4,-100)],null));
        Assert.False(wave.Next()!.Value.CanAct);
        Assert.True(wave.Next()!.Value.CanAct);
        Assert.Throws<ArgumentException>(()=>wave.Resolve([(3,-1)],null));
        Assert.False(wave.Resolve([],null).Fired);
    }
}
