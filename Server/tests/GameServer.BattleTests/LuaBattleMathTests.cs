using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using Xunit;
using static TranKyLoanThe.GameServer.Battle.LuaBattleMath;

namespace TranKyLoanThe.GameServer.Tests.BattleTests;

public class LuaBattleMathTests
{
    private static readonly RollRule Rule = new(100,100,0,10000,10000,10000);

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
