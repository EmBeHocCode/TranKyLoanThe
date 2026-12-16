using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class BattleTargetTests
{
    private static TargetRole Role(int pos,int x,int y,int hp,int max,int power,bool enemy,
        bool main=false,bool counsellor=false)=>new(pos,x,y,enemy,main,counsellor,hp,max,power,key=>(pos*key+7)%17);

    [Fact]
    public void TargetAreasScoresMatrixAndRandomBoundsMatchLuaJit()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("targetSelection");
        Assert.Equal(98,cases.GetArrayLength());
        foreach (var row in cases.EnumerateArray())
        {
            var v=row.EnumerateArray().Take(8).Select(n=>n.GetInt32()).ToArray();
            var a=Role(6,4,2,60,100,3,false,true);
            var b=Role(7,4,3,70,140,1,false);
            var c=Role(11,3,2,20,200,3,false);
            var d=Role(12,7,2,30,60,4,true);
            var e=Role(13,7,3,30,100,4,true,v[5]!=1);
            var f=Role(16,8,4,40,80,1,true);
            var g=Role(17,8,3,90,100,2,true);
            var m1=Role(20,1,3,10,10,1,false,false,true);
            var m2=Role(21,10,3,10,10,1,true,false,true);
            TargetRole[] live=v[5] switch {
                2=>[f,b,g,c,a],3=>[b,c,d,a,e],4=>[a,d],_=>[f,b,g,c,d,a,e]
            };
            var board=new BattleTargets(live,[Role(18,8,2,0,100,1,true),Role(8,4,4,0,100,0,false)],[m1,m2]);
            var caster=v[4] switch { 1=>a,2=>d,_=>m1 };
            var rule=new TargetRule {
                Id=v[0]==1 ? 101 : 102,Area=v[0],Special=v[1],Number=v[2],RemoveCaster=v[3],Type=v[7],
                Range=v[6]==1 ? Enumerable.Range(1,81).Select(i=>i is 41 or 42 or 50 ? 1 : 0).ToArray() : []
            };
            var trace=new List<string>();
            var selected=board.Select(caster,rule,(lo,hi,tag)=>{trace.Add($"{tag}/{lo}/{hi}");return hi-1;});
            trace.Add("T");
            trace.AddRange(selected.Select(r=>r.Position.ToString()));
            Assert.True(row[8].GetString()==string.Join(",",trace),$"Case {row}, got {string.Join(",",trace)}");
        }
    }

    [Fact]
    public void ATriggerRangeIsRolledOnceAndBoundToTheOriginalRole()
    {
        var caster=Role(6,4,2,60,100,3,false,true);
        var enemy=Role(12,7,2,30,60,4,true);
        var other=Role(13,7,3,30,100,4,true);
        var board=new BattleTargets([caster,enemy,other],[],[]);
        var rule=new TargetRule {Id=102,Area=3,Type=1,RemoveCaster=0,Range=[],Special=7,Number=1};
        var definition=new SkillDefinition {
            Id=11,Type=3,Before=[],After=[],Children=[],Initial=[],Growth=[],Phases=[],
            Trigger=new NumericTrigger {Condition=9,Revive=0,Motion=0,DamageType=0,Target=rule}
        };
        var setup=new SkillSetup(new Dictionary<int,SkillDefinition>{{11,definition}},[new SkillInput{Id=11}]);
        var owner=new TriggerOwner(setup,caster.Position,new Dictionary<int,int>(),new Dictionary<int,int>());
        var tags=new List<string>();
        int Roll(int lo,int hi,string tag) { tags.Add(tag); return lo; }
        var check=SkillTriggers.BindRanges(board,[(owner,caster)],Roll);
        int Fire(TargetRole? causer)=>SkillTriggers.Collect([owner],9,1,1,null,check(causer),(_,_)=>true,Roll).Count;
        Assert.Equal(0,Fire(other));
        Assert.Equal(0,Fire(null));
        Assert.Equal(0,Fire(Role(12,7,2,30,60,4,true)));
        Assert.Equal(1,Fire(enemy));
        Assert.Equal(1,Fire(enemy));
        Assert.Equal(["R_2","R_5","R_5"],tags);
        rule.Special=24;
        Assert.Throws<ArgumentException>(()=>board.Select(caster,rule,Roll));
        rule.Special=7;
        rule.Range=[1,0,1];
        Assert.Throws<ArgumentException>(()=>board.Select(caster,rule,Roll));
    }
}
