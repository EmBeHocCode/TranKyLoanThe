using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Configuration;

public sealed partial class AssetCatalog
{
    // BagFragmentSellProxy.getItem and BagFragmentSellCell.getPrice. Only a
    // reviewed single-currency tuple with zero template ID can be projected.
    private static void ImportSales(SqliteConnection db,SqliteTransaction tx,SqliteConnection normal,
        SqliteConnection item,JsonElement source,HashSet<int> extraItems)
    {
        var policy=source.Deserialize<ItemSalePolicy>(ContentJson);
        if (policy is not {Limit:>0,Items.Length:>0})
            throw new InvalidDataException("Missing item sale limit or prices.");
        var ids=new HashSet<int>();
        foreach (var row in policy.Items)
            if (row is not {Sell:1,UnitPrice:>0,CurrencyType:1} ||
                !ids.Add(row.TemplateId) || ItemBagCatalog.TableFor(row.TemplateId) is not ("item_normal" or "item_direct") ||
                !(extraItems.Contains(row.TemplateId) || ContainsItem(normal,item,row.TemplateId)))
                throw new InvalidDataException("Unverified sale template, currency or unit price.");
        Array.Sort(policy.Items,(a,b)=>a.TemplateId.CompareTo(b.TemplateId));
        var json=JsonSerializer.SerializeToUtf8Bytes(policy);
        string revision=Convert.ToHexStringLower(SHA256.HashData(json));
        Execute(db,tx,"""
            INSERT OR IGNORE INTO catalog_revisions VALUES($r,'1.4.4199','reviewed-item-sales');
            INSERT OR IGNORE INTO item_sale_rules VALUES($r,$data);
            INSERT INTO active_config VALUES('item_sales',$r)
              ON CONFLICT(feature) DO UPDATE SET revision_id=excluded.revision_id;
            """,("$r",revision),("$data",System.Text.Encoding.UTF8.GetString(json)));
    }

    public (string Revision,int Limit,Dictionary<int,ItemSaleRule> Rules)? ItemSales()
    {
        using var db=catalog.Open();
        using var query=Command(db,null,"""
            SELECT revision_id,rules_json FROM item_sale_rules JOIN active_config USING(revision_id)
            WHERE feature='item_sales'
            """);
        using var row=query.ExecuteReader();
        if (!row.Read()) return null;
        var policy=JsonSerializer.Deserialize<ItemSalePolicy>(row.GetString(1))!;
        return (row.GetString(0),policy.Limit,policy.Items.ToDictionary(t=>t.TemplateId));
    }
}
