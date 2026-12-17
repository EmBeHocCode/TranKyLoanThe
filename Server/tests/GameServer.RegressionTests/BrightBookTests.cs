using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Modules.Character;
using TranKyLoanThe.GameServer.Modules.Hero;
using TranKyLoanThe.GameServer.Protocol;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.RegressionTests;

// Arithmetic fixtures only. They never enter a player or a release catalog.
public sealed class BrightBookTests
{
    [Fact]
    public void LinesRequireBothEndsAndEarlierPageGiftsUnlockLaterTalents()
    {
        var cells=new Dictionary<int,BookCell>();
        for (int i=1;i<=2;i++)
        {
            int id=i*10;
            cells[id]=new([[1,2],[1,3]],id,i,id,[],5);
            cells[id+1]=new([[11,1000]],id+1,i,id+1,[],6);
            cells[id+2]=new([[111,10]],id+2,i,id+2,[id,id+1],0);
        }
        var policy=new BrightBookPolicy("book","wardrobe",cells,
            new Dictionary<int,int>{{1,5},{2,6},{3,5},{4,6}},
            [new([new([],100,1)],1,5,0,[new([[2,200]],[[2,100]],1,1),new([[3,600]],[[3,300]],2,1)]),
             new([new([[174,1000]],101,1)],2,5,2,[])]);
        BrightBookSlot a=new(1,10,1), b=new(1,11,2), c=new(2,20,3), d=new(2,21,4);
        BookEffects? Run(int sex,params BrightBookSlot[] slots)=>BrightBook.Evaluate(policy,sex,slots);
        Assert.Null(Run(0,a));
        Assert.Null(Run(1,a,c with {FashionId=1}));
        Assert.Null(Run(1,a,a with {FashionId=3}));
        Assert.Null(Run(1,a with {SlotId=12}));
        Assert.Null(Run(1,a with {BookId=2}));
        Assert.Null(Run(1,a with {FashionId=2}));
        Assert.Null(Run(1,a with {FashionId=99}));
        var later=Run(1,a,c,d)!;
        Assert.Equal(new[]{0,1},later.Lines);
        Assert.Equal(0,later.Gifts);
        Assert.False(later.Affixes.ContainsKey(174));
        Assert.Equal(10,later.Affixes[1]);
        var both=Run(2,d,c,b,a)!;
        Assert.Equal(3,both.Gifts);
        Assert.Equal(3,both.AttackDescription);
        Assert.Equal(6,both.AngerDescription);
        Assert.Equal(1,Run(1,a,b,c,d)!.AttackDescription);
        var hero=new HeroEntry(1,500,1,false,1){PrototypeId=500};
        var rule=new HeroFactors(500,[1,4,5,9],new(){[1]=100},null,null,null,null);
        var attributes=new AttributePolicy("base",new([2,3,6],new(){[1]=1},new(){[500]=rule},null));
        HeroAttributeView View(int? slot)=>HeroAttributes.Calculate(hero with {Slot=slot},attributes,null,book:both)!;
        Assert.Equal(100,View(null).Values[0].Current);
        Assert.Equal("base/book",View(1).Revision);
        Assert.Equal(167,View(1).Values[0].Current);
        Assert.Equal(167.2,View(1).WeightedRaw,8);
    }
}
