using Microsoft.Data.Sqlite;
using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record RefinementInputs(long Revision, int CharacterLevel, long EquipmentId, long EquipmentRevision,
    int TemplateId, int Level, long TotalExp, Dictionary<int,long> Quantities);

public sealed partial class SqliteAssetRepository
{
    private static RefinementInputs ReadRefineInputs(SqliteConnection db, SqliteTransaction tx, long owner,
        long revision, int characterLevel, long item, IEnumerable<int> ids)
    {
        using var query=Command(db,tx,"""
            SELECT e.revision,e.template_id,COALESCE(r.progress_level,0),COALESCE(r.total_exp,0)
            FROM equipment_instances e LEFT JOIN equipment_refinement r ON r.equipment_id=e.id
            WHERE e.character_id=$id AND e.id=$item
            """,("$id",owner),("$item",item));
        using var row=query.ExecuteReader();
        if (!row.Read()) throw new GameFault(404,"equipment_unavailable");
        var amounts=new Dictionary<int,long>();
        foreach (var tid in ids)
        {
            using var count=Command(db,tx,"""
                SELECT quantity FROM inventory_stacks WHERE character_id=$id AND item_template_id=$tid
                """,("$id",owner),("$tid",tid));
            amounts.Add(tid,count.ExecuteScalar() as long? ?? 0);
        }
        return new(revision,characterLevel,item,row.GetInt64(0),row.GetInt32(1),row.GetInt32(2),row.GetInt64(3),amounts);
    }

    public RefinementQuote ReadRefinement(string account,long item,IEnumerable<int> ids,
        Func<RefinementInputs,RefinementQuote> evaluate)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var owner=Owner(db,tx,account);
        var result=evaluate(ReadRefineInputs(db,tx,owner.Id,owner.Revision,owner.Level,item,ids));
        tx.Commit();
        return result;
    }

    public RefinementResult Refine(string account, RefineEquipment request, IEnumerable<int> ids,
        Func<RefinementInputs,RefinementResult> evaluate) =>
        Write<RefinementResult>(account,request.RequestId,request.Revision,"refine",JsonSerializer.Serialize(request),
            request.ConfigRevision,(db,tx,id,level)=>
            {
                var input=ReadRefineInputs(db,tx,id,request.Revision,level,request.EquipmentId,ids);
                if (input.EquipmentRevision!=request.EquipmentRevision) throw new GameFault(409,"stale_equipment");
                var next=evaluate(input);
                var key=request.RequestId.ToString("N");
                foreach (var (tid,n) in next.Consumed)
                {
                    using var debit=Command(db,tx,input.Quantities.GetValueOrDefault(tid)==n
                        ? "DELETE FROM inventory_stacks WHERE character_id=$id AND item_template_id=$tid AND quantity=$n"
                        : "UPDATE inventory_stacks SET quantity=quantity-$n WHERE character_id=$id AND item_template_id=$tid AND quantity>$n",
                        ("$id",id),("$tid",tid),("$n",n));
                    if (debit.ExecuteNonQuery()!=1) throw new GameFault(409,"insufficient_materials");
                    Execute(db,tx,"INSERT INTO asset_changes VALUES($id,$key,'item',$tid,0,$delta)",
                        ("$id",id),("$key",key),("$tid",tid),("$delta",-n));
                }
                using var update=Command(db,tx,"""
                    UPDATE equipment_instances SET revision=revision+1
                    WHERE character_id=$id AND id=$item AND revision=$revision
                    """,("$id",id),("$item",input.EquipmentId),("$revision",input.EquipmentRevision));
                if (update.ExecuteNonQuery()!=1) throw new GameFault(409,"stale_equipment");
                Execute(db,tx,"""
                    INSERT INTO equipment_refinement VALUES($item,$level,$exp)
                    ON CONFLICT(equipment_id) DO UPDATE SET progress_level=$level,total_exp=$exp;
                    INSERT INTO refinement_history VALUES($id,$key,$item,$template,$steps,$old,$level,$before,$exp);
                    """,("$id",id),("$key",key),("$item",input.EquipmentId),("$template",input.TemplateId),
                    ("$steps",request.Steps),("$old",input.Level),("$level",next.Level),
                    ("$before",input.TotalExp),("$exp",next.TotalExp));
                return next;
            });
}
