using Microsoft.Data.Sqlite;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record FashionStrengthInput(int FashionId,int Level,int CharacterLevel,long Revision,
    string WardrobeRevision,long Copper,bool Attribute);

public sealed partial class SqliteAssetRepository
{
    private static FashionStrengthQuote ReadFashionCost(SqliteConnection db,SqliteTransaction tx,long owner,
        int characterLevel,long revision,int fashionId,
        Func<FashionStrengthInput,Func<int,long>,FashionStrengthQuote> evaluate)
    {
        using var query=Command(db,tx,"""
            SELECT g.level,g.catalog_revision,w.balance,g.equipped_attribute
            FROM wardrobe_grants g JOIN wallet_balances w ON w.character_id=g.character_id AND w.currency_id='copper'
            WHERE g.character_id=$id AND g.fashion_id=$fid AND g.expires_at IS NULL
            """,("$id",owner),("$fid",fashionId));
        using var rows=query.ExecuteReader();
        if (!rows.Read()) throw new GameFault(409,"fashion_unavailable");
        var input=new FashionStrengthInput(fashionId,rows.GetInt32(0),characterLevel,revision,
            rows.GetString(1),rows.GetInt64(2),rows.GetBoolean(3));
        if (rows.Read()) throw new GameFault(409,"wardrobe_unavailable");
        rows.Close();
        long Stock(int item)
        {
            // A timed lot cannot be charged as a permanent stack. Do not guess spend order.
            using var stock=Command(db,tx,"""
                SELECT (SELECT quantity FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item),
                    EXISTS(SELECT 1 FROM inventory_lots WHERE character_id=$id AND item_template_id=$item AND quantity>0)
                """,("$id",owner),("$item",item));
            using var row=stock.ExecuteReader();
            row.Read();
            if (row.GetBoolean(1)) throw new GameFault(409,"material_order_unverified");
            return row.IsDBNull(0)?0:row.GetInt64(0);
        }
        return evaluate(input,Stock);
    }

    public FashionStrengthQuote FashionCost(string account,int fashionId,
        Func<FashionStrengthInput,Func<int,long>,FashionStrengthQuote> evaluate)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var owner=Owner(db,tx,account);
        var quote=ReadFashionCost(db,tx,owner.Id,owner.Level,owner.Revision,fashionId,evaluate);
        tx.Commit();
        return quote;
    }

    public FashionStrengthResult StrengthenFashion(string account,StrengthenFashion request,
        Func<FashionStrengthInput,Func<int,long>,FashionStrengthQuote> evaluate) =>
        Write<FashionStrengthResult>(account,request.RequestId,request.Revision,"fashion_strength",
            JsonSerializer.Serialize(request),request.ConfigRevision,(db,tx,id,level)=>
            {
                var quote=ReadFashionCost(db,tx,id,level,request.Revision,request.FashionId,evaluate);
                if (quote.ConfigRevision!=request.ConfigRevision) throw new GameFault(409,"catalog_changed");
                if (quote.Level!=request.Level) throw new GameFault(409,"stale_fashion");
                if (quote.Reason!=null) throw new GameFault(409,quote.Reason);
                using var pay=Command(db,tx,"""
                    UPDATE wallet_balances SET balance=balance-$cost
                    WHERE character_id=$id AND currency_id='copper' AND balance>=$cost RETURNING balance
                    """,("$id",id),("$cost",quote.Cost));
                if (pay.ExecuteScalar() is not long after) throw new GameFault(409,"insufficient_copper");
                using var debit=Command(db,tx,quote.Held==quote.Required
                    ? "DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$item AND quantity=$n"
                    : "UPDATE inventory_stacks SET quantity=quantity-$n WHERE character_id=$id AND item_template_id=$item AND quantity>$n",
                    ("$id",id),("$item",quote.MaterialId),("$n",quote.Required));
                if (debit.ExecuteNonQuery()!=1) throw new GameFault(409,"insufficient_materials");
                using var update=Command(db,tx,"""
                    UPDATE wardrobe_grants SET level=level+1 WHERE character_id=$id AND fashion_id=$fid
                        AND level=$old AND expires_at IS NULL AND equipped_attribute=0
                    """,("$id",id),("$fid",quote.FashionId),("$old",quote.Level));
                if (update.ExecuteNonQuery()!=1) throw new GameFault(409,"stale_fashion");
                Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,'item',$item,0,$delta)",
                    ("$id",id),("$key",request.RequestId.ToString("N")),("$item",quote.MaterialId),("$delta",-quote.Required));
                return new(quote.FashionId,quote.Level+1,quote.Revision+1,quote.MaterialId,quote.Required,
                    quote.Held-quote.Required,quote.Cost,after);
            });
}
