using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class PveAttackTests
{
    // Synthetic constants only. No values here are production battle defaults.
    internal static PveDamageRules Config()=>new()
    {
        Critical=[100,100,100,9100,7300,7200],Parry=[100,100,200,9500],Hit=[100,100,100,9700,7500,7100],
        Physical=[2,3],Spell=[4,5],FloatingDamage=400,ShatterDefense=2300,EnvironmentLimit=700,
        DodgeReduction=3700,RageTeam=[10000,6200,3100],CommonTeam=[7100,4600,2300]
    };

    private static AttackUnit Unit(int n,int offset)
    {
        int b=n+offset;
        double Attribute(int i)=>i switch
        {
            >=216=>(b*811+i*297)%11000,
            >=34 and <=39=>(b*13+i*17)%101,
            109 when n%8==0=>0,
            4 or 5=>(b*79+i*113)%2200,
            9 or 2 or 3=>(b*127+i*283)%1900,
            7 or 6 or 8=>(b*17+i*53)%400,
            _=>(b*307+i*733)%6500-500
        };
        return new AttackUnit(Attribute,b%6,b%5==0,b%7==0,8200+n*11,n%3==0 ? 170 : 0,n%2==0 ? 910.25 : 0);
    }

    private static PreparedSkill Prepare(int n,int channel)
    {
        int[] types=[0,1,2,3,4,101,102,103];
        var def=new SkillDefinition
        {
            Id=11,Type=n%2+1,RageCost=n%2==0 ? 100 : null,Channel=channel,
            Before=[],After=[],Children=[],Phases=[],Growth=[],
            Initial=Enumerable.Range(1,30).Select(i=>new double[]{i,i is >=7 and <=9 ? n%13 : (n*113+i*283)%11000}).ToArray(),
            Attack=new DirectAttack {DamageType=types[n%8],SkipCrit=n%5==0 ? 1 : 0,SkipParry=n%7==0 ? 1 : 0,
                SkipDodge=n%4==0 ? 1 : 0,ReplaceBase=n%11==0 ? 1 : 0,Special=0}
        };
        return new SkillSetup(new Dictionary<int,SkillDefinition>{{11,def}},[new SkillInput{Id=11}]).Ordered.Single();
    }

    [Fact]
    public void AllSixChannelsMatchUnitCalculatorOnOneRandomStream()
    {
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"battle-luajit-4199.json")));
        var cases=fixture.RootElement.GetProperty("pveAttacks");
        Assert.Equal(64,cases.GetArrayLength());
        var config=Config();
        foreach (var row in cases.EnumerateArray())
        {
            int n=row[0].GetInt32();
            var random=new BattleRandom([(uint)(n*991)],1);
            var output=new List<string>();
            for (int channel=1;channel<=6;channel++)
            {
                var r=PveAttack.Determine(Unit(n,1),Unit(n,4),Prepare(n,channel),config,n%3+1,random,new CombatRestrictions());
                output.Add(FormattableString.Invariant($"{r.Flags}:{r.Damage}:{r.Cure}:{r.ActorPower}:{r.TargetPower}:{r.KillPower}:{r.Vampirism}"));
            }
            output.AddRange(random.Trace.Select(d=>$"{d.Tag}:{d.Value}"));
            Assert.Equal(row[1].GetString(),string.Join(",",output));
        }
    }

    [Fact]
    public void MissingRatesAndTeamCoefficientsFailBeforeRandomDraws()
    {
        var rules=Config();
        var random=new BattleRandom([2],1);
        var actor=Unit(3,1);
        var target=Unit(3,4);
        var skill=Prepare(3,2);
        var state=new CombatRestrictions();
        Assert.Throws<ArgumentOutOfRangeException>(()=>PveAttack.Determine(actor,target,skill,rules,4,random,state));
        rules.Critical[0]=0;
        Assert.Throws<ArgumentException>(()=>PveAttack.Determine(actor,target,skill,rules,1,random,state));
        Assert.Empty(random.Trace);
    }
}
