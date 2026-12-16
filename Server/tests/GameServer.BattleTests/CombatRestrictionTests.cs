using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class CombatRestrictionTests
{
    [Fact]
    public void BuffManagerImmunityAndAllFiveSameCastPoliciesMatchLua()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("buffStack");
        Assert.Equal(23,cases.GetArrayLength());
        var state=new CombatRestrictions();
        var list=new List<BuffTiming>();
        int key=0;
        foreach (var row in cases.EnumerateArray())
        {
            var arg=row.EnumerateArray().Take(7).Select(n=>n.GetInt32()).ToArray();
            var rule=new BuffRule {Id=arg[0],Type=arg[0]%2+1,SameCastType=arg[1],Prototype=arg[2],Priority=arg[3],
                BaseCount=arg[4],Limit=2,SpecialImmune=77,EffectState=4,EffectTrigger=0,Jingli=0,
                Force=0,BanCommon=0,BanAngry=0,BanTrigger=1,Durations=[[1,1],[2,1],[3,1]]};
            var immunity=new BuffImmunity{BlocksBuffs=arg[6]==1,BlocksDebuffs=arg[6]==2};
            if (arg[6]==3) immunity.States.Add(77);
            if (arg[6]==4) immunity.States.Add(4);
            if (arg[6]==5) immunity.BuffIds.Add(rule.Id);
            if (arg[6]==6) immunity.InnateStates.Add(4);
            var trace=new List<string>();
            int Roll(int lo,int hi,string tag)
            {
                trace.Add(tag);
                return tag=="R_3" ? 10000 : arg[5];
            }
            var added=BuffTiming.TryApply(rule,state,++key,1,2,10000,Roll,immunity);
            if (added!=null && !list.Contains(added)) list.Add(added);
            trace.Add("A");
            trace.AddRange(list.Where(b=>b.Active).Select(b=>$"{b.Key}/{b.BuffId}/{b.Count}/{b.RoundsLeft}"));
            Assert.Equal(row[7].GetString(),string.Join(",",trace));
            Assert.Equal(list.Count(b=>b.Active),state.Trigger);
        }
    }

    [Fact]
    public void IndependentBuffRollBoundsAndRoundExpiryFollowLua()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("buffTiming");
        Assert.Equal(25,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            var state=new CombatRestrictions();
            var rule=new BuffRule {
                Id=41,EffectState=4,SameCastType=1,EffectTrigger=0,Jingli=row[1].GetInt32(),
                BanCommon=1,BanAngry=0,BanTrigger=1,Force=0,Durations=[[0,1],[2,3],[1,0],[3,2]]
            };
            var trace=new List<string>();
            int Roll(int lo,int hi,string tag)
            {
                trace.Add($"{tag}/{lo}/{hi}");
                return row[tag=="R_3" ? 2 : 3].GetInt32();
            }
            var buff=BuffTiming.TryApply(rule,state,1001,0,7,row[0].GetInt32(),Roll);
            if (buff!=null)
            {
                foreach (var (round,position) in new[]{(1,49),(2,6),(2,7),(5,3),(5,4),(100,1)})
                {
                    buff.Advance(round,position);
                    trace.Add($"{buff.AddedRound}/{buff.RoundsLeft}/{(buff.Active ? 1 : 0)}");
                    Assert.Equal(buff.Active ? 1L : 0L,state.Trigger);
                }
                state.Remove(1001);
                var error=Assert.Throws<ArgumentOutOfRangeException>(()=>state.Apply(1001,1,0,0,0));
                Assert.Equal("key",error.ParamName);
            }
            Assert.Equal(row[4].GetString(),string.Join(",",trace));
            Assert.Equal(0,state.ActiveCount);
        }
    }

    private static SkillSetup Skills(int? oppose)
    {
        SkillDefinition Def(int id,int kind,int? bypass=null)=>new() {
            Id=id,Type=kind,Initial=[],Growth=[],Children=[],Before=[],After=[],Phases=[],
            Trigger=kind!=3 ? null : new NumericTrigger {Condition=9,DamageType=0,Motion=0,Revive=0,OpposeDebuff=bypass}
        };
        var rules=new[]{Def(11,1),Def(12,2),Def(13,3,oppose),Def(14,3,1)};
        return new SkillSetup(rules.ToDictionary(d=>d.Id),rules.Select(d=>new SkillInput{Id=d.Id}));
    }

    [Fact]
    public void LuaJitRestrictionsAndForceDodgeMatchInOrder()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var rows=fixture.RootElement.GetProperty("buffStates");
        Assert.Equal(21,rows.GetArrayLength());
        var skills=Skills(0);
        var state=new CombatRestrictions();
        int rolls=0;
        int Gate(PreparedSkill s)=>state.Allows(skills,s) ? 1 : 0;
        foreach (var row in rows.EnumerateArray())
        {
            int key=row[1].GetInt32(),value=row[2].GetInt32(),hit=-1;
            switch (row[0].GetString())
            {
                case "add": state.Apply(key,1,value,1,0); break;
                case "repeat": state.Repeat(key); break;
                case "remove": state.Remove(key); break;
                case "dodge": state.ApplyForceDodge(key,value<0 ? null : value,1); break;
                case "hit":
                    hit=state.Hit(i=>i==216 ? 10000 : 0,_=>0,_=>0,value==1,
                        new RollRule(100,100,0,10000,10000,10000),
                        (lo,hi,tag)=>{Assert.Equal((0,10000,"R_11"),(lo,hi,tag)); rolls++;return 0;}) ? 1 : 0;
                    break;
                default: throw new InvalidOperationException("Unknown fixture step.");
            }
            var actual=new long[]{state.Common,state.Angry,state.Trigger,state.ForceDodge,state.ActiveCount,
                Gate(skills.Common!),Gate(skills.Angry!),Gate(skills.Triggers[0]),Gate(skills.Triggers[1]),hit,rolls};
            Assert.Equal(row.EnumerateArray().Skip(3).Select(v=>v.GetInt64()),actual);
        }
    }

    [Fact]
    public void BannedTriggerStillRollsButDoesNotSpendACharge()
    {
        var owner=new TriggerOwner(Skills(0),6,new Dictionary<int,int>(),new Dictionary<int,int>());
        owner.Restrictions.Apply(1,0,0,1,0);
        var stream=new BattleRandom([1],1);
        var accepted=SkillTriggers.Collect([owner],9,1,1,null,(_,_)=>true,(_,_)=>true,stream.Next);
        Assert.Equal(14,Assert.Single(accepted).Skill.Id);
        Assert.Equal(["R_5","R_5"],stream.Trace.Select(r=>r.Tag));
        Assert.Equal(9999,owner.Skills.Triggers[0].Trigger!.Remaining);
        Assert.Equal(9998,owner.Skills.Triggers[1].Trigger!.Remaining);
        var missing=new TriggerOwner(Skills(null),6,new Dictionary<int,int>(),new Dictionary<int,int>());
        missing.Restrictions.Apply(1,0,0,1,0);
        Assert.Throws<NotSupportedException>(()=>SkillTriggers.Collect([owner,missing],9,1,2,null,
            (_,_)=>true,(_,_)=>true,stream.Next));
        Assert.Equal(2,stream.Trace.Count);
        owner.Restrictions.Remove(1);
        Assert.Equal(2,SkillTriggers.Collect([owner],9,1,3,null,(_,_)=>true,(_,_)=>true,stream.Next).Count);
    }
}
