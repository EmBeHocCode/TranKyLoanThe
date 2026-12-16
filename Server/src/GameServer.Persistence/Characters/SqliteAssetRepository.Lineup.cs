using System.Text.Json;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed partial class SqliteAssetRepository
{
    public LineupReceipt Arrange(string account, SaveBattleLineup request, string? active,
        IReadOnlyList<(int Position,int Level)> cells) =>
        Write<LineupReceipt>(account,request.RequestId,request.Revision,"battle_lineup",JsonSerializer.Serialize(request),
            active,(db,tx,id,level)=>
            {
                if (active==null) throw new GameFault(503,"arrangement_unverified");
                if (request.ConfigRevision!=active) throw new GameFault(409,"catalog_changed");
                if (request.Heroes is not {Length:6} || cells.Count!=6) throw new GameFault(400,"invalid_lineup");
                var members=new HashSet<long>();
                using var query=Command(db,tx,"""
                    SELECT hero_instance_id,slot FROM formation_slots WHERE character_id=$id AND mode='main'
                    """,("$id",id));
                bool main=false;
                using (var rows=query.ExecuteReader())
                    while (rows.Read())
                    {
                        members.Add(rows.GetInt64(0));
                        main|=rows.GetInt32(1)==1;
                    }
                if (!main) throw new GameFault(409,"starter_required");
                for (int i=0;i<cells.Count;i++)
                {
                    var hero=request.Heroes[i];
                    if (hero==0) continue;
                    if (level<cells[i].Level) throw new GameFault(409,"slot_locked");
                    if (!members.Remove(hero)) throw new GameFault(409,"formation_changed");
                }
                if (members.Count!=0) throw new GameFault(409,"formation_changed");
                Execute(db,tx,"DELETE FROM formation_slots WHERE character_id=$id AND mode='battle'",("$id",id));
                for (int i=0;i<cells.Count;i++)
                    if (request.Heroes[i]>0)
                        Execute(db,tx,"INSERT INTO formation_slots VALUES($id,'battle',$pos,$hero)",
                            ("$id",id),("$pos",cells[i].Position),("$hero",request.Heroes[i]));
                return new(request.Revision+1);
            });
}
