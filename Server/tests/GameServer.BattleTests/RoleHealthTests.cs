using System.Globalization;
using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class RoleHealthTests
{
    private static RoundRole Role(int id,bool enemy)
    {
        var skill=new SkillDefinition { Id=11,Type=2,Before=[],After=[],Phases=[],Children=[],Initial=[],Growth=[] };
        var setup=new SkillSetup(new Dictionary<int,SkillDefinition>{{11,skill}},[new SkillInput{Id=11}]);
        return new RoundRole(id,id,enemy,setup,new CombatRestrictions(),0,100,null);
    }

    [Fact]
    public void ConsecutiveHealthChangesMatchOriginalLua()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("healthChanges");
        Assert.Equal(158,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            int mode=row[2].GetInt32(),protection=row[3].GetInt32();
            var team=new TeamShield(protection is 1 or 2 ? 15 : 0);
            var hero=new RoleHealth(Role(1,false),team,60,100,protection>=2 ? 20 : 0,protection>=2 ? 50 : 0)
            {
                State=(HealthState)row[1].GetInt32(),
                DamageLimit=row[4].GetInt32()==1 ? 35 : null,
                HealLimit=row[4].GetInt32()==1 ? 15 : null
            };
            if (protection is 1 or 2) { hero.AddShield(12); hero.AddShield(30); }
            var attacker=new RoleHealth(Role(9,true),new TeamShield(0),100,100,0,0);
            int calls=0;
            double applied=0;
            var trace=new List<string>();
            foreach (double delta in new[]{row[0].GetDouble(),-5,-7})
            {
                hero.BeginActiveSkill(trace.Count==2 ? 10 : 9);
                int before=calls;
                var hit=hero.Change(delta,mode==3 ? null : attacker,mode is 1 or 2,mode==2,target=>
                {
                    calls++;
                    if (row[5].GetInt32()==1) target.State|=HealthState.Undead;
                });
                Assert.Equal(calls>before,hit.Lethal);
                applied+=hit.Applied;
                bool dead=hero.CheckDeath();
                double[] values=[hit.Reported,hero.Current,applied,hero.DamageReceived,
                    attacker.DamageDealt,attacker.HealingDone,team.Amount,hero.Shields.FirstOrDefault(),
                    hero.Shields.Count,hero.Energy,calls,dead ? 1 : 0];
                trace.Add(string.Join(":",values.Select(n=>n.ToString(CultureInfo.InvariantCulture))));
                if (dead) break;
            }
            Assert.Equal(row[6].GetString(),string.Join(",",trace));
        }
    }

    [Fact]
    public void EnergyThresholdAndBypassMatchTwoRoundsOfLua()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("gildedEnergy");
        Assert.Equal(128,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            var hero=new RoleHealth(Role(1,false),new TeamShield(0),1000,1000,100,100);
            var attacker=new RoleHealth(Role(2,true),new TeamShield(0),1000,1000,100,100);
            var limit=hero.Gild;
            limit.Add(1,139,row[0].GetInt32());
            if (row[1].GetInt32()>=0) attacker.Gild.Add(1,141,row[1].GetInt32());
            bool stack=row[3].GetInt32()==1;
            if (stack) { limit.Add(2,139,1500); attacker.Gild.Add(2,141,2500); }
            var trace=new List<string>();
            foreach (int amount in new[]{row[2].GetInt32(),15,11,20,31})
            {
                if (trace.Count==2)
                {
                    limit.BeginRound(2);
                    if (stack) { Assert.True(limit.Remove(2)); Assert.True(attacker.Gild.Remove(2)); }
                }
                hero.BeginActiveSkill(2);
                var hit=hero.Change(-amount,attacker,false,false,skillId:trace.Count<3 ? 11 : 12);
                double[] values=[hit.Reported,hero.Current,hero.Energy,limit.RoundUsage,
                    limit.Protected ? 1 : 0,limit.RemainingTriggers];
                trace.Add(string.Join(":",values.Select(n=>n.ToString(CultureInfo.InvariantCulture))));
            }
            Assert.Equal(row[4].GetString(),string.Join(",",trace));
        }
    }

    [Fact]
    public void EnergyTriggerBudgetIsPerRoleAndDoesNotResetAtRoundBoundary()
    {
        var hero=new RoleHealth(Role(1,false),new TeamShield(0),100,100,50,50);
        var energy=hero.Gild;
        energy.Add(1,139,0);
        Assert.Throws<ArgumentException>(()=>energy.Add(1,139,2500));
        Assert.Throws<ArgumentException>(()=>energy.Add(2,140,10000));
        Assert.Throws<ArgumentOutOfRangeException>(()=>energy.BeginRound(1));
        for (int round=1;round<=101;round++)
        {
            if (round>1) energy.BeginRound(round);
            hero.BeginActiveSkill(2);
            hero.Change(-10,null,false,false,skillId:round);
            Assert.Equal(Math.Max(100-round,0),energy.RemainingTriggers);
            Assert.Equal(round<=100 ? 50 : 40,energy.Current);
        }
        Assert.True(energy.Remove(1));
        Assert.False(energy.Remove(1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>hero.Change(-10,null,false,false,skillId:0));
        Assert.Equal(40,energy.Current);
    }

    [Fact]
    public void ServerAppliesOneChangeAndClientKeepsLastPhaseRemainder()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("phases");
        Assert.Equal(42,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            var skill=new SkillDefinition { Id=11,Type=2,Before=[],After=[],Children=[],Initial=[],Growth=[],
                Phases=row[0].EnumerateArray().Select(v=>v.GetInt32()).ToArray() };
            var setup=new SkillSetup(new Dictionary<int,SkillDefinition>{{11,skill}},[new SkillInput{Id=11}]);
            int delta=row[1].GetInt32();
            var hp=new RoleHealth(Role(2,true),new TeamShield(0),150,300,0,0);
            var change=hp.Change(delta,null,false,false);
            Assert.Equal(row[2].GetString(),change.Applied.ToString(CultureInfo.InvariantCulture));
            foreach (var simple in new[]{true,false})
            {
                double[] packets=setup.Common!.PresentationDeltas(delta,simple);
                Assert.Equal(row[simple ? 3 : 4].GetString(),
                    string.Join(",",packets.Select(n=>n.ToString(CultureInfo.InvariantCulture))));
                Assert.Equal(delta,packets.Sum());
            }
            Assert.Equal(150+delta,hp.Current);
        }
    }

    [Fact]
    public void TeamShieldIsConsumedOnceAndDefeatedRoleMissesQueuedAttack()
    {
        var caster=Role(1,false);
        var foe=Role(2,true);
        var ally=Role(3,true);
        var team=new TeamShield(50);
        var first=new RoleHealth(foe,team,100,100,0,0);
        var second=new RoleHealth(ally,team,100,100,0,0);
        var source=new RoleHealth(caster,new TeamShield(0),100,100,0,0);
        var queue=new PveRoundQueue([foe,ally,caster],1);
        Assert.Same(caster,queue.Next().Role);
        Assert.True(queue.ResolveCast(2,null).Fired);
        Assert.Equal((0d,0d,false),second.Change(-30,source,false,false));
        var amount=LuaBattleMath.PhysicalDamage(140,_=>0,_=>0,0,0);
        Assert.Equal((-120d,-100d,true),first.Change(-amount,source,false,false));
        Assert.False(foe.Dead);
        Assert.True(first.CheckDeath());
        Assert.True(foe.Dead);
        Assert.Equal(0,team.Amount);
        Assert.Equal(170,source.DamageDealt);
        var skipped=queue.Next();
        Assert.Same(foe,skipped.Role);
        Assert.False(skipped.CanAct);
        Assert.Same(ally,queue.Next().Role);
        Assert.Throws<InvalidOperationException>(()=>first.Change(10,source,false,false));
        Assert.Throws<ArgumentException>(()=>second.Change(double.NaN,null,false,false));
        Assert.Throws<ArgumentOutOfRangeException>(()=>second.AddShield(-10));
        Assert.Equal(100,second.Current);
    }
}
