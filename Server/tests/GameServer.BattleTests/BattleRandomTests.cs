using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class BattleRandomTests
{
    [Fact]
    public void LuaJitDigestMatchesEveryStateIndexBoundTagAndResult()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("randomStreams");
        Assert.Equal(7,cases.GetArrayLength());
        var seeds=cases.EnumerateArray().Select(x=>x[0].GetUInt32()).ToArray();
        (int Min,int Max,string? Tag)[] inputs=[(1,6,"R_2"),(1,5,"R_2"),(0,10000,"R_5"),(0,10000,"R_7"),
            (2,4,"R_1"),(1,1,null),(-3,3,"test"),(0,10000,"R_8")];
        for (int wave=1;wave<=seeds.Length;wave++)
        {
            var stream=new BattleRandom(seeds,wave);
            var row=cases[wave-1];
            Assert.Equal(1024,row[1].GetInt32());
            for (int i=0;i<1024;i++)
            {
                var arg=inputs[i%inputs.Length];
                Assert.InRange(stream.Next(arg.Min,arg.Max,arg.Tag),arg.Min,arg.Max);
            }
            string encoded=string.Join(",",stream.Trace.Select(r=>FormattableString.Invariant(
                $"{r.Index}/{r.State}/{r.Minimum}/{r.Maximum}/{r.Tag}/{r.Value}")));
            Assert.Equal(row[2].GetString(),Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(encoded))));
        }
    }

    [Fact]
    public void WaveSeedAndOrderAreEnforcedEvenWhenValuesMatch()
    {
        uint[] seeds=[1,1];
        var original=new BattleRandom(seeds,1);
        Assert.Throws<ArgumentOutOfRangeException>(()=>new BattleRandom(seeds,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new BattleRandom(seeds,3));
        Assert.Throws<ArgumentOutOfRangeException>(()=>original.Next(2,1));
        Assert.Empty(original.Trace);
        original.Next(0,0,"R_2");
        var replay=new BattleRandom(seeds,1);
        Assert.Throws<InvalidOperationException>(()=>replay.CheckTrace(original));
        replay.Next(0,0,"R_2");
        replay.CheckTrace(original);
        Assert.Throws<InvalidOperationException>(()=>replay.CheckTrace(new BattleRandom(seeds,2)));
        var changed=new BattleRandom(seeds,1);
        changed.Next(0,0,"R_5");
        Assert.Throws<InvalidOperationException>(()=>changed.CheckTrace(original));
        changed=new BattleRandom(seeds,1);
        changed.Next(0,1,"R_2");
        Assert.Equal(0,changed.Trace.Single().Value);
        Assert.Throws<InvalidOperationException>(()=>changed.CheckTrace(original));
    }

    [Fact]
    public void SelectionTriggerAndHitUseOneStreamPerWave()
    {
        var caster=new TargetRole(6,4,2,false,true,false,60,100,3,_=>0);
        var enemy1=new TargetRole(12,7,2,true,false,false,30,60,4,_=>0);
        var enemy2=new TargetRole(13,7,3,true,false,false,30,100,4,_=>0);
        var board=new BattleTargets([caster,enemy1,enemy2],[],[]);
        var rule=new TargetRule{Id=102,Area=3,Type=1,RemoveCaster=0,Range=[],Special=7,Number=1};
        var skill=new SkillDefinition {
            Id=11,Type=3,Before=[],After=[],Children=[],Initial=[],Growth=[],Phases=[],
            Trigger=new NumericTrigger{Condition=9,Revive=0,Motion=0,DamageType=0,Target=rule}
        };
        BattleRandom Run()
        {
            var random=new BattleRandom([1],1);
            var setup=new SkillSetup(new Dictionary<int,SkillDefinition>{{11,skill}},[new SkillInput{Id=11}]);
            var owner=new TriggerOwner(setup,6,new Dictionary<int,int>(),new Dictionary<int,int>());
            var range=SkillTriggers.BindRanges(board,[(owner,caster)],random.Next);
            Assert.Empty(SkillTriggers.Collect([owner],9,1,1,null,range(enemy2),(_,_)=>true,random.Next));
            Assert.Single(SkillTriggers.Collect([owner],9,1,1,null,range(enemy1),(_,_)=>true,random.Next));
            LuaBattleMath.Hit(caster.Attr,enemy1.Attr,i=>setup.Triggers[0].Attributes[i],false,
                new RollRule(100,100,0,10000,10000,10000),random.Next);
            Assert.Equal(["R_2","R_5","R_7"],random.Trace.Select(d=>d.Tag));
            return random;
        }
        Run().CheckTrace(Run());
    }
}
