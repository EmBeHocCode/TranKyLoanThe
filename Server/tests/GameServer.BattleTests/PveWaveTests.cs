using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class PveWaveTests
{
    private static RoleHealth[] Team()
    {
        var definitions=new[]
        {
            new SkillDefinition{Id=11,Type=1,Channel=1,RageCost=100,Before=[],After=[],Initial=[],Growth=[],Phases=[],Children=[]},
            new SkillDefinition{Id=12,Type=2,Before=[],After=[],Initial=[],Growth=[],Phases=[],Children=[]}
        }.ToDictionary(s=>s.Id);
        var shields=new[]{new TeamShield(0),new TeamShield(0)};
        return Enumerable.Range(1,4).Select(id=>
        {
            var skills=new SkillSetup(definitions,[new SkillInput{Id=11},new SkillInput{Id=12}]);
            var role=new RoundRole(id,id,id>2,skills,new CombatRestrictions(),id%2==1 ? 100 : 0,100,null);
            return new RoleHealth(role,shields[id>2 ? 1 : 0],100,100,0,0);
        }).ToArray();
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
