using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Shop;

// A price projection, never an authorization to charge a wallet or grant a stack.
public sealed record GoldShopQuote(int RequiredLevel,bool LevelMet,int Remaining,int BatchLimit,
    int LuaPageLimit,int DisplayDiscount,long UnitGold,long TotalGold,bool EnoughGold);

public sealed class GoldShopPricing
{
    public string Revision { get; }
    public int RequiredLevel { get; }
    public int BatchLimit { get; }
    public ExecutionShopInfo Information { get; }
    private readonly int baseGold,baseQuota,multiFactor;
    private readonly (int Bound,int Value)[] vipBonus,increase,discount;

    // Scope is the single, level-gated 22102 offer in shop 8. Other currencies,
    // multiple costs or gate types require their own reviewed rules.
    public static GoldShopPricing Load(byte[] reader,string expectedSha256)
    {
        var revision=Convert.ToHexStringLower(SHA256.HashData(reader));
        if (!revision.Equals(expectedSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Gold shop reader revision mismatch.");
        using var doc=JsonDocument.Parse(reader,new JsonDocumentOptions {AllowDuplicateProperties=false});
        var root=doc.RootElement;
        var missing=root.GetProperty("missing");
        bool complete=missing.ValueKind switch {
            JsonValueKind.Object=>!missing.EnumerateObject().Any(),
            JsonValueKind.Array=>missing.GetArrayLength()==0,
            _=>false
        };
        if (!complete || root.TryGetProperty("error",out _) || root.GetProperty("version").GetString()!="1.4.4199")
            throw new InvalidDataException("Incomplete gold shop reader.");
        var tables=root.GetProperty("tables");
        JsonElement Row(string name,int id)
        {
            var found=tables.GetProperty(name).EnumerateArray().Where(r=>r.GetProperty("id").GetInt32()==id).ToArray();
            return found.Length==1 ? found[0] : throw new InvalidDataException("Missing or duplicate "+name+" row.");
        }
        var shop=Row("shop_config",8);
        if (shop.TryGetProperty("function_node_id",out _))
            throw new InvalidDataException("Unreviewed shop unlock condition.");
        return new(revision,shop.GetProperty("id").GetInt32(),Row("gold_ware",1),Row("current_config",1));
    }

    private GoldShopPricing(string revision,int shopId,JsonElement offer,JsonElement config)
    {
        Revision=revision;
        static int Number(string? text,int minimum=1) =>
            int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out int n) && n>=minimum
                ? n : throw new InvalidDataException("Invalid shop rule number.");
        string Field(string name)=>offer.GetProperty(name).GetString()??"";
        int PairValue(string name,string code)
        {
            var pair=Field(name).Split('|');
            if (pair.Length!=2 || pair[0]!=code) throw new InvalidDataException("Unsupported "+name);
            return Number(pair[1]);
        }
        (int,int)[] Bands(string name)
        {
            int last=-1;
            return Field(name).Split(',').Select(entry=>{
                var pair=entry.Split('|');
                if (pair.Length!=2 || Number(pair[0],0)<=last)
                    throw new InvalidDataException("Invalid or unordered "+name);
                last=Number(pair[0],0);
                return (last,Number(pair[1],0));
            }).ToArray();
        }
        if (Field("ware_type")!="1" || Field("item_id_num")!="4|22102|1" ||
            offer.EnumerateObject().Any(p=>p.Name is not ("id" or "ware_type" or "item_id_num" or
                "ware_limit" or "item_price" or "ware_buy_limit" or "vip_buy_increase" or "increase_array" or "sale_array")))
            throw new InvalidDataException("Unsupported gold shop offer.");
        RequiredLevel=PairValue("ware_limit","1");
        baseGold=PairValue("item_price","2");
        baseQuota=Number(Field("ware_buy_limit"));
        BatchLimit=Number(config.GetProperty("shop_gold_buy_limit").GetString());
        multiFactor=Number(config.GetProperty("shop_multi_refresh").GetString());
        vipBonus=Bands("vip_buy_increase");
        increase=Bands("increase_array");
        discount=Bands("sale_array");
        // Do not extrapolate past the last price band, even for multi_tag=1.
        long maxQuota=(long)baseQuota*Math.Max(1,multiFactor)+vipBonus.Max(b=>b.Value);
        if (maxQuota>increase[^1].Bound)
            throw new InvalidDataException("Price schedule does not cover the shop quota.");
        var item=Field("item_id_num").Split('|');
        Information=new(shopId,offer.GetProperty("id").GetInt32(),Number(item[1]),Number(item[2]),
            Number(Field("item_price").Split('|')[0]),baseGold,RequiredLevel,revision);
    }

    // BaseShopData.parseData obtains multi_tag and the current buy count from
    // the server. Player level alone does not imply a multiplied quota.
    public GoldShopQuote Quote(int level,int? vip,int? bought,bool? multi,long gold,int quantity)
    {
        if (level<1 || gold<0 || vip is null or <0 || vip>vipBonus[^1].Bound ||
            bought is null or <0 || multi==null)
            throw new GameFault(409,"shop_state_unverified");
        if (quantity<1 || quantity>BatchLimit) throw new GameFault(400,"invalid_quantity");
        // ShopItem:getCurrentBuyNum is inclusive; getCurrentIncreaseGold is exclusive.
        int quota=baseQuota*(multi.Value ? multiFactor : 1)+vipBonus.First(b=>vip.Value<=b.Bound).Value;
        int remaining=Math.Max(0,quota-bought.Value);
        if (quantity>remaining) throw new GameFault(409,"shop_limit");
        long Unit(int prior)=>(long)baseGold+increase.First(b=>prior<b.Bound).Value;
        long total=0;
        for (int i=0;i<quantity;i++) total=checked(total+Unit(bought.Value+i));
        // BaseShopBuyPanel:getBuyNums stops on equality and returns hasNum-1.
        // Preserve that raw UI result (including -1 at zero gold) separately
        // from checkMoney, which accepts exactly the amount charged.
        int pages=-1;
        long cost=0;
        while (cost<gold && pages<Math.Min(remaining,BatchLimit))
        {
            pages++;
            if (pages==Math.Min(remaining,BatchLimit)) break;
            cost=checked(cost+Unit(bought.Value+pages));
        }
        // ShopItemUI:getDiscountNum supplies a badge. getVipPrice does not
        // multiply the already tiered price by the displayed discount.
        int badge=discount.FirstOrDefault(b=>bought.Value<b.Bound).Value;
        return new(RequiredLevel,level>=RequiredLevel,remaining,BatchLimit,pages,badge,
            Unit(bought.Value),total,gold>=total);
    }
}
