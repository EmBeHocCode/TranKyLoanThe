using Microsoft.Data.Sqlite;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteAssetRepository
{
    public void InitializeBags(BagPolicy policy)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred:false);
        SeedBags(db,tx,policy,null);
        tx.Commit();
    }

    internal static void SeedBags(SqliteConnection db, SqliteTransaction tx, BagPolicy policy, long? character)
    {
        // V3 Dev has no expansion purchases or VIP progression. Never infer
        // how an explicit pre-existing capacity was obtained.
        foreach (var rule in policy.Rules)
        {
            using var seed = Command(db,tx,"""
                INSERT INTO character_bag_limits(character_id,bag,capacity)
                SELECT id,$kind,$capacity FROM characters WHERE ($owner IS NULL OR id=$owner)
                ON CONFLICT(character_id,bag) DO NOTHING RETURNING character_id
                """, ("$owner",character),("$kind",rule.Kind),("$capacity",rule.Capacity(0)));
            var ids = new List<long>();
            using (var rows=seed.ExecuteReader())
                while(rows.Read()) ids.Add(rows.GetInt64(0));
            foreach (var id in ids)
                Execute(db,tx,"INSERT INTO bag_progress VALUES($id,$kind,0,0,$policy)",
                    ("$id",id),("$kind",rule.Kind),("$policy",policy.Revision));
        }
    }

    private static List<BagQuote> Quotes(SqliteConnection db, SqliteTransaction tx, long owner, BagPolicy policy)
    {
        using var query = Command(db,tx,"""
            SELECT p.bag,p.purchases,l.capacity FROM bag_progress p
            JOIN character_bag_limits l USING(character_id,bag)
            WHERE p.character_id=$owner AND p.vip_level=0 ORDER BY p.bag
            """, ("$owner",owner));
        using var rows=query.ExecuteReader();
        var quotes=new List<BagQuote>();
        while (rows.Read())
        {
            var rule=policy.Rules.Single(x=>x.Kind==rows.GetString(0));
            int purchases=rows.GetInt32(1), capacity=rows.GetInt32(2);
            if (purchases>rule.Limit || rule.Capacity(purchases)!=capacity) continue;
            quotes.Add(new(rule.Kind,capacity,purchases,rule.Step,rule.Limit,rule.Price(purchases),policy.Revision));
        }
        return quotes;
    }

    public ExpansionResult Expand(string account, ExpandBag request, BagPolicy? policy) =>
        Write<ExpansionResult>(account,request.RequestId,request.Revision,"expand_bag",
            JsonSerializer.Serialize(request),request.PolicyRevision,(db,tx,id,_) =>
            {
                if (policy==null) throw new GameFault(409,"capacity_unverified");
                if (policy.Revision!=request.PolicyRevision) throw new GameFault(409,"catalog_changed");
                var quote=Quotes(db,tx,id,policy).SingleOrDefault(x=>x.Bag==request.Bag)
                    ?? throw new GameFault(409,"capacity_unverified");
                if (request.Purchases!=quote.Purchases) throw new GameFault(409,"bag_changed");
                var price=quote.Gold ?? throw new GameFault(409,"bag_limit");
                using var debit=Command(db,tx,"""
                    UPDATE wallet_balances SET balance=balance-$price
                    WHERE character_id=$id AND currency_id='gold' AND balance >= $price RETURNING balance
                    """, ("$id",id),("$price",price));
                if (debit.ExecuteScalar() is not long after) throw new GameFault(409,"insufficient_gold");
                var capacity=checked(quote.Capacity+quote.Step);
                Execute(db,tx,"""
                    UPDATE character_bag_limits SET capacity=$capacity WHERE character_id=$id AND bag=$bag;
                    UPDATE bag_progress SET purchases=purchases+1,policy_revision=$policy
                      WHERE character_id=$id AND bag=$bag;
                    INSERT INTO bag_expansions VALUES($id,$bag,$n,$key,$price,$after,$capacity);
                    """, ("$id",id),("$bag",request.Bag),("$capacity",capacity),("$policy",policy.Revision),
                    ("$n",quote.Purchases+1),("$key",request.RequestId.ToString("N")),("$price",price),("$after",after));
                return new(request.Revision+1,request.Bag,quote.Purchases+1,capacity,price,after);
            });
}
