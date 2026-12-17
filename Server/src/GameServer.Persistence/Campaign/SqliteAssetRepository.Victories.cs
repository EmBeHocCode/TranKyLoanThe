using System.Text.Json;
using System.Text.Json.Serialization;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

// Formation is ordered by main slot, with zero for a vacant slot.
public sealed record ResolvedVictory(Guid BattleId,long CharacterId,long Revision,string ConfigRevision,
    int ChapterId,int StageId,long[] Formation,int Stars,int EliteBits,int? ConfirmedElitePassed=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? LevelRevision=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? DeploymentRevision=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] long? AttemptsValidUntil=null);
public sealed record VictoryUpdate(int Passed,int BestStars,int BestBits,int Cost,int Remaining,
    MainHeroProgress? Progress);
public sealed record SavedCombatant(long Hero,int Template,int Prototype);

public sealed partial class SqliteAssetRepository
{
    public VictoryReceipt SettleVictory(string account,ResolvedVictory result,string digest,
        Func<CampaignSnapshot,int,long,IReadOnlyDictionary<int,SavedCombatant>,VictoryUpdate> evaluate,
        (byte[] Recording,byte[] Boundary)? replay=null) =>
        Write<VictoryReceipt>(account,result.BattleId,result.Revision,"campaign_victory",
            JsonSerializer.Serialize(new {result,digest}),result.ConfigRevision,(db,tx,id,_)=>
            {
                if (result.CharacterId!=id) throw new GameFault(409,"battle_owner_mismatch");
                var key=result.BattleId.ToString("N");
                using var seen=Command(db,tx,"SELECT 1 FROM campaign_victories WHERE battle_id=$key",("$key",key));
                if (seen.ExecuteScalar()!=null) throw new GameFault(409,"battle_already_settled");
                var formation=new long[6];
                var saved=new Dictionary<int,SavedCombatant>();
                using var slots=Command(db,tx,"""
                    SELECT f.slot,h.id,f.mode,h.template_id,h.prototype_id FROM formation_slots f
                    JOIN hero_instances h ON h.id=f.hero_instance_id AND h.character_id=f.character_id
                    WHERE f.character_id=$id AND f.mode IN ('main','battle')
                    """,("$id",id));
                using (var rows=slots.ExecuteReader())
                    while (rows.Read())
                    {
                        int slot=rows.GetInt32(0);
                        long hero=rows.GetInt64(1);
                        if (rows.GetString(2)=="battle") saved.Add(slot,new(hero,rows.GetInt32(3),rows.GetInt32(4)));
                        else if (slot is >=1 and <=6) formation[slot-1]=hero;
                        else throw new GameFault(409,"formation_changed");
                    }
                if (!formation.SequenceEqual(result.Formation)) throw new GameFault(409,"formation_changed");
                var time=clock??TimeProvider.System;
                // Ownership and the protagonist flag determine who earns EXP, never a slot index.
                int template;
                long exp;
                using (var main=Command(db,tx,"""
                    SELECT c.template_id,c.exp FROM characters c
                    JOIN hero_instances h ON h.character_id=c.id AND h.is_main=1
                    WHERE c.id=$id AND h.template_id=c.template_id AND h.level=c.level AND h.exp=c.exp AND h.id=$starter
                    """,("$id",id),("$starter",formation[0])))
                using (var row=main.ExecuteReader())
                {
                    if (!row.Read()) throw new GameFault(409,"main_hero_mismatch");
                    template=row.GetInt32(0);
                    exp=row.GetInt64(1);
                }
                recovery?.Settle(db,tx,account,time.GetUtcNow().ToUnixTimeSeconds(),revisionHandledByCaller:true);
                var snapshot=SqliteCampaignReader.Read(db,tx,account,time);
                if (result.AttemptsValidUntil!=snapshot.DailyUntil) throw new GameFault(409,"campaign_window_changed");
                var change=evaluate(snapshot,template,exp,saved);
                long now=time.GetUtcNow().ToUnixTimeSeconds();
                if (snapshot.DailyUntil is long until)
                {
                    if (GameCalendar.Boundary(now)!=until) throw new GameFault(409,"campaign_window_changed");
                    Execute(db,tx,"""
                        UPDATE campaign_daily_windows SET valid_until=$until WHERE character_id=$id;
                        INSERT OR IGNORE INTO campaign_chapters VALUES($id,$chapter,0);
                        INSERT INTO campaign_attempts VALUES($id,$chapter,$stage,0,0,$until)
                        ON CONFLICT(character_id,stage_id) DO UPDATE SET passes=0,resets=0,valid_until=$until
                        WHERE chapter_id=$chapter AND valid_until<=$now;
                        """,("$id",id),("$chapter",result.ChapterId),("$stage",result.StageId),("$now",now),("$until",until));
                }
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
                if (change.Progress is {AppliedExp:>0} progress)
                {
                    using var grant=Command(db,tx,"""
                        UPDATE characters SET level=$level,exp=$exp WHERE id=$id;
                        UPDATE hero_instances SET level=$level,exp=$exp,revision=revision+1
                        WHERE character_id=$id AND is_main=1;
                        """,("$id",id),("$level",progress.Level),("$exp",progress.Exp));
                    if (grant.ExecuteNonQuery()!=2) throw new GameFault(409,"main_hero_mismatch");
                }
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
                if (replay is { } archive)
                    Execute(db,tx,"INSERT INTO campaign_replays VALUES($key,$recording,$boundary)",
                        ("$key",key),("$recording",archive.Recording),("$boundary",archive.Boundary));
                return new(result.Revision+1,result.ChapterId,result.StageId,change.Passed,
                    change.BestStars,change.BestBits,change.Remaining,balance,change.Progress);
            });
}
