using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class PveRoundQueueTests
{
    private static RoundRole Role(int id,bool passive=false,int? cost=120,double? power=null)
    {
        SkillDefinition Rule(int type)=>new() { Id=type,Type=type,Before=[],After=[],Children=[],Initial=[],Growth=[],Phases=[],
            RageCost=type==1 ? cost : null,Channel=type==1 && cost!=null ? (id==2 ? 3 : 1) : null };
        var skills=new SkillSetup(new[]{Rule(1),Rule(2)}.ToDictionary(d=>d.Id),
            passive ? [] : [new SkillInput{Id=1},new SkillInput{Id=2}]);
        var state=new CombatRestrictions();
        if (id==3 || id==6) state.Apply(1,id==6 ? 1 : 0,id==3 ? 1 : 0,0,0);
        return new RoundRole(id,id,id>4,skills,state,power??(id==7 ? 99 : 100),200,id switch{4=>0,5=>2,_=>null});
    }

    [Fact]
    public void EveryDispatchMatchesFightRoundAndAttackRound()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("pveRounds");
        Assert.Equal(56,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            int turn=row[0].GetInt32(),hp=row[2].GetInt32(),scenario=row[3].GetInt32();
            bool auto=row[1].GetInt32()==1;
            var members=new[]{4,7,2,6,3,5,1}.ToDictionary(i=>i,i=>Role(i,scenario==4 && i==2));
            var queue=new PveRoundQueue(members.Values,turn);
            if (scenario!=0)
            {
                queue.QueueRage(auto,hp,hp);
                queue.QueueRage(auto,hp,hp);
            }
            if (scenario==1) members[1].Dead=true;
            if (scenario==2) members[5].Dead=true;
            if (scenario is 3 or 5)
            {
                members[1].ChangePower(-1,false);
                members[5].Restrictions.Apply(1,0,1,0,0);
                if (scenario==3) queue.RemoveInvalidRage();
            }
            if (scenario==6) members[2].Dead=members[6].Dead=true;
            var trace=new List<string>();
            while (queue.Peek() is { } peek)
            {
                int before=queue.Count;
                var next=queue.Next();
                Assert.Same(peek,next.Role);
                Assert.Equal(before-1,queue.Count);
                if (next.CanAct) queue.ResolveCast(0,null);
                trace.Add($"{peek.Id}:{next.Skill.Type}:{next.AttackIndex}:{next.Remaining}:{(next.CanAct ? 1 : 0)}");
            }
            Assert.Equal(row[4].GetString(),string.Join(",",trace));
            Assert.Throws<InvalidOperationException>(()=>queue.Next());
        }
    }

    [Fact]
    public void RageCostAndBlockedGainsMatchSentSkillAndChangeSavePower()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("rageChanges");
        Assert.Equal(72,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            var arg=row.EnumerateArray().Take(6).Select(v=>v.GetInt32()).ToArray();
            var role=Role(1,cost:arg[0],power:135);
            var queue=new PveRoundQueue([role,Role(7)],1);
            queue.QueueRage(true,50,50);
            Assert.Same(role.Skills.Angry,queue.Next().Skill);
            if (arg[3]==1) role.Restrictions.Apply(1,0,1,0,0);
            var cast=queue.ResolveCast(arg[2],arg[1]<0 ? null : arg[1]);
            double after=role.Power;
            Assert.Equal(after-135,cast.PowerDelta);
            double delta=role.ChangePower(arg[4],arg[5]==1);
            Assert.Equal(row[6].GetString(),$"{(cast.Fired ? 1 : 0)}:{after}:{delta}:{role.Power}");
        }
    }

    [Fact]
    public void InvalidInputsDoNotCreateTurnsAndSidesUseTheirOwnHealth()
    {
        var a=Role(2);
        var b=Role(5);
        Assert.Throws<ArgumentException>(()=>new PveRoundQueue([a,a],1));
        Assert.Throws<ArgumentException>(()=>new PveRoundQueue([a,new RoundRole(9,a.Position,false,a.Skills,a.Restrictions,100,200,1)],1));
        Assert.Throws<NotSupportedException>(()=>Role(1,cost:null));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new PveRoundQueue([a,b],0));
        var queue=new PveRoundQueue([a,b],1);
        Assert.Throws<ArgumentException>(()=>queue.QueueRage(true,double.NaN,80));
        Assert.Equal(2,queue.Count);
        queue.QueueRage(true,81,80);
        Assert.Same(b,queue.Next().Role);
        Assert.Throws<InvalidOperationException>(()=>queue.Next());
        Assert.Throws<ArgumentException>(()=>queue.ResolveCast(1,-1));
        Assert.False(queue.ResolveCast(0,null).Fired);
        Assert.Throws<InvalidOperationException>(()=>queue.ResolveCast(1,null));
        Assert.Same(a,queue.Next().Role);
        Assert.Equal((true,0d),queue.ResolveCast(1,null));
        queue.QueueRage(true,80,81);
        Assert.Same(a,queue.Next().Role);
        Assert.Equal((true,-100d),queue.ResolveCast(1,null));
        var second=queue.Next();
        Assert.Same(b,second.Role);
        Assert.Equal(0,second.Remaining);
        Assert.Equal((true,-25d),queue.ResolveCast(1,25));
        queue.QueueRage(true,80,80);
        Assert.Equal(1,queue.Count);
        Assert.Same(b.Skills.Common,queue.Next().Skill);
        queue.ResolveCast(1,null);
    }
}
