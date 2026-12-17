using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Shop;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.UnitTests;

public sealed class GoldShopPricingTests
{
    // Synthetic prices, thresholds and quantities. No inventory or wallet is written.
    private static GoldShopPricing Fixture(string increase="2|0,4|3,12|6",string? digest=null,
        string price="2|8",string gate="1|9",string reward="4|22102|1")
    {
        var reader=JsonSerializer.SerializeToUtf8Bytes(new {
            version="1.4.4199",missing=new {},tables=new {
                current_config=new[]{new {id=1,shop_gold_buy_limit="5",shop_multi_refresh="3"}},
                shop_config=new[]{new {id=8,refresh_time="000000"}},
                gold_ware=new[]{new {id=1,ware_type="1",item_id_num=reward,ware_limit=gate,item_price=price,
                    ware_buy_limit="2",vip_buy_increase="0|1,2|3,4|6",increase_array=increase,sale_array="2|4,4|6"}}
            }});
        return GoldShopPricing.Load(reader,digest??Convert.ToHexStringLower(SHA256.HashData(reader)));
    }

    [Fact]
    public void StaticDetailsExposeNoAccountOrCurrentPriceFields()
    {
        var rules=Fixture();
        var info=rules.Information;
        Assert.Equal((8,1,22102,1,2,8,9),(info.ShopId,info.WareId,info.TemplateId,info.Quantity,
            info.CurrencyType,info.BaseGold,info.MinimumLevel));
        Assert.Equal(rules.Revision,info.Revision);
        Assert.False(info.PurchaseSupported);
        var json=JsonSerializer.SerializeToElement(info,JsonSerializerOptions.Web);
        Assert.Equal(9,json.EnumerateObject().Count());
        Assert.False(json.GetProperty("purchaseSupported").GetBoolean());
    }

    [Fact]
    public void TieredPriceAndBadgeUsePriorCountWhileVipUsesInclusiveUpperLevel()
    {
        var rules=Fixture();
        var under=rules.Quote(8,0,0,false,200,3);
        Assert.False(under.LevelMet);
        Assert.Equal(3,under.Remaining);
        Assert.Equal(27,under.TotalGold);
        Assert.Equal(4,under.DisplayDiscount);
        var cross=rules.Quote(9,2,1,false,44,4);
        Assert.True(cross.LevelMet);
        Assert.Equal(4,cross.Remaining);
        Assert.Equal(8,cross.UnitGold);
        Assert.Equal(44,cross.TotalGold); // 8+11+11+14
        Assert.True(cross.EnoughGold);
        Assert.Equal(3,cross.LuaPageLimit);
        Assert.Equal(6,rules.Quote(9,2,2,false,90,1).DisplayDiscount);
        Assert.Equal(0,rules.Quote(9,2,4,false,90,1).DisplayDiscount);
        Assert.Equal(8,rules.Quote(100,3,0,false,500,1).Remaining);
        var multi=rules.Quote(100,3,0,true,500,1);
        Assert.Equal(12,multi.Remaining);
        Assert.Equal(5,multi.LuaPageLimit);
    }

    [Theory]
    [InlineData(0,-1,false)]
    [InlineData(7,0,false)]
    [InlineData(8,0,true)]
    [InlineData(9,1,true)]
    [InlineData(16,1,true)]
    [InlineData(27,2,true)]
    [InlineData(28,3,true)]
    public void NavigatorRetainsLuaBoundaryIndependentlyOfFunds(long gold,int pages,bool enough)
    {
        var result=Fixture().Quote(9,0,0,false,gold,1);
        Assert.Equal(pages,result.LuaPageLimit);
        Assert.Equal(enough,result.EnoughGold);
    }

    [Fact]
    public void RejectsUnverifiedStateQuotaAndMixedPriceSources()
    {
        var rules=Fixture();
        void Reject(string code,int? vip,int? bought,bool? multi,int quantity) =>
            Assert.Equal(code,Assert.Throws<GameFault>(()=>rules.Quote(9,vip,bought,multi,100,quantity)).Code);
        Reject("shop_state_unverified",null,0,false,1);
        Reject("shop_state_unverified",0,null,false,1);
        Reject("shop_state_unverified",0,0,null,1);
        Reject("shop_state_unverified",5,0,false,1);
        Reject("shop_limit",0,3,false,1);
        Reject("shop_limit",0,2,false,2);
        Reject("invalid_quantity",3,0,true,6);
        Reject("invalid_quantity",0,0,false,0);
        Assert.Throws<InvalidDataException>(()=>Fixture(digest:new string('0',64)));
        Assert.Throws<InvalidDataException>(()=>Fixture(price:"2|8,1|5"));
        Assert.Throws<InvalidDataException>(()=>Fixture(gate:"7|5"));
        Assert.Throws<InvalidDataException>(()=>Fixture(reward:"4|22202|1"));
        Assert.Throws<InvalidDataException>(()=>Fixture("2|0,2|4,12|6"));
        Assert.Throws<InvalidDataException>(()=>Fixture("2|0,4|3,11|6"));
    }
}
