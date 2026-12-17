using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

public sealed class HeroHudComponentTests
{
    [Fact]
    public void TeamPowerRequiresVerifiedSourcesAndRoundsOnceAfterReserveAndAnimals()
    {
        // Synthetic LuaJIT comparison. Reserve contributes 25725, animal 18250.
        var affixes=new Dictionary<int,double>
        {
            [1]=100,[11]=2500,[111]=5,[174]=5000,[2]=7,[12]=5000,
            [32]=3,[9]=30,[109]=6,[19]=1000,[172]=2500
        };
        var weights=new Dictionary<int,double> {[1]=100,[2]=100,[32]=100,[9]=100};
        Assert.Equal(5d,HeroAttributes.CalculateHudTotal([4500,2000],[affixes],[affixes],weights));
        Assert.Equal(3d,HeroAttributes.CalculateHudTotal([4275],[affixes],[],weights));
        Assert.Equal(2d,HeroAttributes.CalculateHudTotal([1750],[],[affixes],weights));
        Assert.Equal(1d,HeroAttributes.CalculateHudTotal([1749.99],[],[affixes],weights));
        Assert.Equal(0d,HeroAttributes.CalculateHudTotal([],[],[],weights));
        Assert.Null(HeroAttributes.CalculateHudTotal([null],[],[],weights));
        Assert.Null(HeroAttributes.CalculateHudTotal([1],null,[],weights));
        Assert.Null(HeroAttributes.CalculateHudTotal([1],[],null,weights));
        Assert.Null(HeroAttributes.CalculateHudTotal([1],[],[null],weights));
        Assert.Null(HeroAttributes.CalculateHudTotal([double.NaN],[],[],weights));
    }

    [Fact]
    public void AsyncHeroContributionUsesExtraBranchWithoutDirectBookBonuses()
    {
        // Arithmetic fixture only. No player data or catalog imports.
        var row=new HeroFactors(500,[1,4,5,9],new()
            {[1]=100,[2]=20,[3]=10,[12]=2500,[13]=1000,[32]=4},null,null,null,null);
        var policy=new AttributePolicy("base",new([2,3,6],new(){[1]=1,[2]=1,[3]=1,[32]=1},
            new(){[500]=row},new(){[700]=new(new(){[2]=5,[12]=1250},null)}));
        var hero=new HeroEntry(1,500,1,false,1){PrototypeId=500};
        hero.Arms.Add(new(700,1,1));
        var book=new BookEffects("book",[],0,0,0,new Dictionary<int,long>
            {[1]=7,[11]=1250,[2]=100,[12]=1000,[32]=9});
        var result=HeroAttributes.Calculate(hero,policy,null,book:book)!;
        // Full 107*1.125, reduced 25*1.375, 10*1.1 and 4. No per-key floor.
        Assert.Equal(169.75,result.HudComponentRaw!.Value,8);
        Assert.Equal(120.375+125*1.475+11+13,result.WeightedRaw,8);
        Assert.Equal(120,result.Values[0].Current);
        Assert.Null(HeroAttributes.Calculate(hero with {Slot=null},policy,null,book:book)!.HudComponentRaw);
    }
}
