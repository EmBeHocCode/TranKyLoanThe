using Microsoft.Data.Sqlite;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record ReinforcementInputs(long Revision, int CharacterLevel, long EquipmentId,
    long EquipmentRevision, int TemplateId, int Level, long Copper);

public sealed partial class SqliteAssetRepository
{
    private static ReinforcementInputs ReadArm(SqliteConnection db, SqliteTransaction tx, long owner,
        long revision, int level, long item)
    {
        using var query=Command(db,tx,"""
            SELECT e.revision,e.template_id,e.level,w.balance FROM equipment_instances e
            LEFT JOIN wallet_balances w ON w.character_id=e.character_id AND w.currency_id='copper'
            WHERE e.character_id=$id AND e.id=$item
            """,("$id",owner),("$item",item));
        using var row=query.ExecuteReader();
        if (!row.Read()) throw new GameFault(404,"equipment_unavailable");
        if (row.IsDBNull(2)) throw new GameFault(409,"equipment_level_unknown");
        if (row.IsDBNull(3)) throw new GameFault(409,"wallet_unavailable");
        return new(revision,level,item,row.GetInt64(0),row.GetInt32(1),row.GetInt32(2),row.GetInt64(3));
    }

    public ReinforcementQuote ReadReinforcement(string account, long item,
        Func<ReinforcementInputs,ReinforcementQuote> evaluate)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var owner=Owner(db,tx,account);
        var result=evaluate(ReadArm(db,tx,owner.Id,owner.Revision,owner.Level,item));
        tx.Commit();
        return result;
    }

    public ReinforcementResult Reinforce(string account, ReinforceEquipment request,
        Func<ReinforcementInputs,ReinforcementQuote> evaluate) =>
        Write<ReinforcementResult>(account,request.RequestId,request.Revision,"reinforce",JsonSerializer.Serialize(request),
            request.ConfigRevision,(db,tx,id,level)=>
            {
                var input=ReadArm(db,tx,id,request.Revision,level,request.EquipmentId);
                if (input.EquipmentRevision!=request.EquipmentRevision) throw new GameFault(409,"stale_equipment");
                var quote=evaluate(input);
                if (request.ConfigRevision!=quote.ConfigRevision) throw new GameFault(409,"catalog_changed");
                if (quote.Reason!=null) throw new GameFault(409,quote.Reason);
                var offer=quote.Offers.SingleOrDefault(x=>x.Mode==request.Mode)
                    ?? throw new GameFault(409,"reinforcement_outcome_unknown");
                using var pay=Command(db,tx,"""
                    UPDATE wallet_balances SET balance=balance-$cost
                    WHERE character_id=$id AND currency_id='copper' AND balance>=$cost RETURNING balance
                    """,("$id",id),("$cost",offer.Copper));
                if (pay.ExecuteScalar() is not long after) throw new GameFault(409,"insufficient_copper");
                using var update=Command(db,tx,"""
                    UPDATE equipment_instances SET level=$new,revision=revision+1
                    WHERE character_id=$id AND id=$item AND level=$old AND revision=$revision
                    """,("$new",offer.TargetLevel),("$old",input.Level),("$id",id),("$item",input.EquipmentId),
                    ("$revision",input.EquipmentRevision));
                if (update.ExecuteNonQuery()!=1) throw new GameFault(409,"stale_equipment");
                Execute(db,tx,"""
                    INSERT INTO equipment_reinforcements VALUES($id,$key,$item,$template,$mode,$old,$new,$cost,$after)
                    """,("$id",id),("$key",request.RequestId.ToString("N")),("$item",input.EquipmentId),
                    ("$template",input.TemplateId),("$mode",request.Mode),("$old",input.Level),
                    ("$new",offer.TargetLevel),("$cost",offer.Copper),("$after",after));
                return new(request.Revision+1,input.EquipmentId,input.EquipmentRevision+1,input.Level,
                    offer.TargetLevel,offer.Copper,after);
            });
}
