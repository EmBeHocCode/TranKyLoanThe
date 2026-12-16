using System.Text.Json;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

// Formation is ordered by main slot, with zero for a vacant slot.
public sealed record ResolvedVictory(Guid BattleId,long CharacterId,long Revision,string ConfigRevision,
    int ChapterId,int StageId,long[] Formation,int Stars,int EliteBits,int? ConfirmedElitePassed=null);
public sealed record VictoryUpdate(int Passed,int BestStars,int BestBits,int Cost,int Remaining);

public sealed partial class SqliteAssetRepository
{
    public VictoryReceipt SettleVictory(string account,ResolvedVictory result,string digest,
        Func<CampaignSnapshot,VictoryUpdate> evaluate) =>
        Write<VictoryReceipt>(account,result.BattleId,result.Revision,"campaign_victory",
            JsonSerializer.Serialize(new {result,digest}),result.ConfigRevision,(db,tx,id,_)=>
            {
                if (result.CharacterId!=id) throw new GameFault(409,"battle_owner_mismatch");
                var key=result.BattleId.ToString("N");
                using var seen=Command(db,tx,"SELECT 1 FROM campaign_victories WHERE battle_id=$key",("$key",key));
                if (seen.ExecuteScalar()!=null) throw new GameFault(409,"battle_already_settled");
                var formation=new long[6];
                using var slots=Command(db,tx,"""
                    SELECT slot,hero_instance_id FROM formation_slots WHERE character_id=$id AND mode='main'
                    """,("$id",id));
                using (var rows=slots.ExecuteReader())
                    while (rows.Read()) formation[rows.GetInt32(0)-1]=rows.GetInt64(1);
                if (!formation.SequenceEqual(result.Formation)) throw new GameFault(409,"formation_changed");
                var time=clock??TimeProvider.System;
                var change=evaluate(SqliteCampaignReader.Read(db,tx,account,time));
                long now=time.GetUtcNow().ToUnixTimeSeconds();
                using var attempt=Command(db,tx,"""
                    UPDATE campaign_attempts SET passes=passes+1
                    WHERE character_id=$id AND chapter_id=$chapter AND stage_id=$stage AND valid_until>$now
                    """,("$id",id),("$chapter",result.ChapterId),("$stage",result.StageId),("$now",now));
                if (attempt.ExecuteNonQuery()!=1) throw new GameFault(409,"stage_terms_unverified");
                using var charge=Command(db,tx,"""
                    UPDATE wallet_balances SET balance=balance-$cost
                    WHERE character_id=$id AND currency_id='execution' AND balance>=$cost RETURNING balance
                    """,("$cost",change.Cost),("$id",id));
                if (charge.ExecuteScalar() is not long balance) throw new GameFault(409,"insufficient_execution");
                Execute(db,tx,"""
                    UPDATE campaign_chapters SET passed=$passed WHERE character_id=$id AND chapter_id=$chapter;
                    INSERT INTO campaign_victories(battle_id,character_id,chapter_id,stage_id,report_hash,config_revision,
                        owner_revision,stars,elite_bits,best_stars,best_bits,spent,execution_after,remaining,settled_at)
                    VALUES($key,$id,$chapter,$stage,$digest,$config,$revision,$stars,$bits,$best,$combined,$cost,$balance,$left,$now);
                    """,("$passed",change.Passed),("$id",id),("$chapter",result.ChapterId),("$stage",result.StageId),
                    ("$key",key),("$digest",digest),("$config",result.ConfigRevision),("$revision",result.Revision+1),
                    ("$stars",result.EliteBits==0 ? result.Stars : ChapterStars.Count(result.EliteBits)),
                    ("$bits",result.EliteBits),("$best",change.BestStars),("$combined",change.BestBits),
                    ("$cost",change.Cost),("$balance",balance),("$left",change.Remaining),("$now",now));
                return new(result.Revision+1,result.ChapterId,result.StageId,change.Passed,
                    change.BestStars,change.BestBits,change.Remaining,balance);
            });
}
