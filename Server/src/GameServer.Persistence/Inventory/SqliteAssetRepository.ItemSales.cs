using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteAssetRepository
{
    public SaleReceipt Sell(string account,SellItems request,
        (string Revision,int Limit,Dictionary<int,ItemSaleRule> Rules)? policy) =>
        Write<SaleReceipt>(account,request.RequestId,request.Revision,"item_sale",JsonSerializer.Serialize(request),
            policy?.Revision,(db,tx,id,_)=>
            {
                if (policy is not { } prices) throw new GameFault(409,"sale_unverified");
                if (request.ConfigRevision!=prices.Revision) throw new GameFault(409,"catalog_changed");
                if (request.Stacks.Length>prices.Limit) throw new GameFault(409,"sale_limit");
                var key=request.RequestId.ToString("N");
                // BagFragmentSellPanel._initData fixes BUTTONITEM to COPPER.
                const string currency="copper";
                long amount=0;
                foreach (var stack in request.Stacks)
                {
                    if (!prices.Rules.TryGetValue(stack.TemplateId,out var rule) || rule.Sell!=1 || rule.UnitPrice<=0)
                        throw new GameFault(409,"sale_unverified");
                    if (rule.CurrencyType!=1) throw new GameFault(409,"sale_unverified");
                    // Only non-expiring whole stacks. An expected count is a precondition,
                    // never the source of the payout. Lots remain untouched.
                    using var debit=Command(db,tx,"""
                        DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item
                        AND quantity=$expected RETURNING quantity
                        """,("$id",id),("$item",stack.TemplateId),("$expected",stack.Quantity));
                    if (debit.ExecuteScalar() is not long held || held<=0) throw new GameFault(409,"sale_stack_changed");
                    if (held>(long.MaxValue-amount)/rule.UnitPrice) throw new GameFault(409,"balance_limit");
                    amount+=held*rule.UnitPrice;
                    Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,'item',$item,0,$delta)",
                        ("$id",id),("$key",key),("$item",stack.TemplateId),("$delta",-held));
                }
                if (amount<=0) throw new GameFault(400,"invalid_sale");
                var hash=Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {request,currency,amount})));
                SqliteRewardRepository.Credit(db,tx,id,
                    [("$id",id),("$kind","item_sale"),("$key",key),("$period","once")],hash,
                    [new CurrencyCredit(currency,amount)],[],(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds());
                return new(request.Revision+1,request.Stacks.Length,currency,amount);
            });
}
