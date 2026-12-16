using System.Text.Json;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed partial class OwnedAssetTests
{
    [Fact]
    public void HeroUnionsFollowDeployedPrototypesAndOnlyTheWearersArms()
    {
        var factors=new HeroFactors(500,[1,4,5,9],new(){[1]=100,[4]=10},null,null,null,null)
            {UnionIds=[22,21,23]};
        var rules=new AttributeRules([2,3,6],new(){[1]=2,[4]=1},new(){[500]=factors},
            new(){[113001]=new(new(){[1]=1},null)})
        {
            Unions=new()
            {
                [21]=new(2,[113002,113001],[[1,2],[1,3]]),
                [22]=new(1,[500,501],[[4,5]]),
                [23]=new(4,[501,502],[[11,500]],500,1)
            }
        };
        using (var db=new SqliteDatabase(path+".catalog.sqlite3").Open())
        using (var tx=db.BeginTransaction())
        {
            Execute(db,tx,"""
                INSERT INTO attribute_rules VALUES($r,$rules);
                INSERT INTO active_config VALUES('attributes',$r);
                """,("$r",Revision),("$rules",JsonSerializer.Serialize(rules)));
            tx.Commit();
        }
        var service=new HeroAttributes(catalog);
        var first=new HeroEntry(1,500,1,false,1){PrototypeId=500,OwnerRevision=12};
        var second=new HeroEntry(2,700,1,false,2){PrototypeId=501};
        second.Arms.Add(new(113001,1,1));
        HeroAttributeView View(HeroEntry a,HeroEntry b) => service.Apply(new([a,b])).Heroes[0].Attributes!;
        var without=View(first,second with {Slot=null});
        Assert.Empty(without.ActiveUnionIds!);
        Assert.Equal(new[]{22,21,23},without.EvaluatedUnionIds);
        Assert.Equal(100,without.Values[0].Current);
        var combined=View(first,second);
        Assert.Equal(new[]{22,23},combined.ActiveUnionIds);
        Assert.Equal(105,combined.Values[0].Current);
        Assert.Equal(15,combined.Values[1].Current);
        first.Arms.Add(new(113001,1,1));
        var equipped=View(first,second);
        Assert.Equal(new[]{21,22,23},equipped.ActiveUnionIds);
        Assert.Equal(111,equipped.Values[0].Current);
        Assert.Equal(237.6,equipped.WeightedRaw,8);
        Assert.Equal("12",equipped.OwnerRevision);
        Assert.Null(View(first with {Slot=null},second).ActiveUnionIds);
        Assert.Equal(new[]{21},View(first,second with {Slot=null}).ActiveUnionIds);
        var alternate=View(first,second with {PrototypeId=502});
        Assert.Equal(new[]{21,23},alternate.ActiveUnionIds);
        Assert.Null(HeroAttributes.Calculate(first,new(Revision,rules),null));
    }
}
