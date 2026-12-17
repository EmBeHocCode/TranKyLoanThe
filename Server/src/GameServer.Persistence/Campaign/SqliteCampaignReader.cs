using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Protocol;
using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record CampaignAttempts(int ChapterId, int Resets, int Passes);
public sealed record CampaignBest(int ChapterId,int Stars,int Bits,string ConfigRevision);
public sealed record CampaignSnapshot(long Revision, int Level, int? Claimed, long? PeakForce,
    string? CatalogRevision, Dictionary<int,int> Passed, Dictionary<int,CampaignAttempts> Attempts)
{
    public Dictionary<int,CampaignBest> Best { get; } = [];
    public long? Execution { get; init; }
    public bool? HasSweepTicket { get; init; }
    public long? DailyUntil { get; init; }
    public long ServerTime { get; init; }
}

public sealed class SqliteCampaignReader(SqliteDatabase database, TimeProvider? clock=null,
    SqliteExecutionClock? recovery=null)
{
    public (int Stage,string Digest,byte[] Recording,byte[] Boundary) Replay(string account,Guid battle)
    {
        using var db=database.Open();
        using var query=Command(db,null,"""
            SELECT v.stage_id,v.report_hash,r.recording,r.boundary
            FROM characters c JOIN campaign_victories v ON v.character_id=c.id
            JOIN campaign_replays r ON r.battle_id=v.battle_id
            WHERE c.account_id=$owner AND v.battle_id=$battle
            """,("$owner",account),("$battle",battle.ToString("N")));
        using var row=query.ExecuteReader();
        if (!row.Read()) throw new GameFault(404,"replay_unavailable");
        return (row.GetInt32(0),row.GetString(1),(byte[])row[2],(byte[])row[3]);
    }

    public VictoryHistory[] History(string account,int stageId)
    {
        if (stageId<1) throw new GameFault(400,"invalid_stage");
        using var db=database.Open();
        using var query=Command(db,null,"""
            SELECT v.battle_id,v.chapter_id,v.stage_id,v.owner_revision,v.stars,v.elite_bits,
                   v.best_stars,v.best_bits,v.spent,v.execution_after,v.remaining,v.settled_at,v.config_revision,
                   r.result_json,EXISTS(SELECT 1 FROM campaign_replays p WHERE p.battle_id=v.battle_id)
            FROM characters c JOIN campaign_victories v ON v.character_id=c.id
            LEFT JOIN asset_receipts r ON r.character_id=v.character_id AND r.request_id=v.battle_id
                AND r.operation='campaign_victory' AND r.config_revision=v.config_revision
            WHERE c.account_id=$account AND v.stage_id=$stage ORDER BY v.owner_revision DESC LIMIT 20
            """,("$account",account),("$stage",stageId));
        using var rows=query.ExecuteReader();
        var history=new List<VictoryHistory>();
        while (rows.Read()) history.Add(new(Guid.ParseExact(rows.GetString(0),"N"),rows.GetInt32(1),rows.GetInt32(2),
            rows.GetInt64(3),rows.GetInt32(4),rows.GetInt32(5),rows.GetInt32(6),rows.GetInt32(7),rows.GetInt32(8),
            rows.GetInt64(9),rows.GetInt32(10),rows.GetInt64(11),rows.GetString(12),
            rows.IsDBNull(13) ? null : System.Text.Json.JsonSerializer.Deserialize<VictoryReceipt>(rows.GetString(13))?.Progress,
            rows.GetBoolean(14)));
        return history.ToArray();
    }

    public (CampaignSnapshot Campaign,LocalProfile Profile,RosterView Roster) ReadDeployment(string account)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:recovery?.Enabled!=true);
        recovery?.Settle(db,tx,account,(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds());
        var (profile,roster)=SqliteCharacterRepository.ReadFormationSnapshot(db,tx,account);
        var campaign=Read(db,tx,account,clock??TimeProvider.System);
        tx.Commit();
        return (campaign,profile,roster);
    }

    public CampaignSnapshot Read(string account,int? sweepItemId=null)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:recovery?.Enabled!=true);
        recovery?.Settle(db,tx,account,(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds());
        var result=Read(db,tx,account,clock??TimeProvider.System,sweepItemId);
        tx.Commit();
        return result;
    }

    internal static CampaignSnapshot Read(SqliteConnection db,SqliteTransaction tx,string account, TimeProvider time,
        int? sweepItemId=null)
    {
        long now=time.GetUtcNow().ToUnixTimeSeconds();
        using var header=Command(db,tx,"""
            SELECT c.id,c.revision,c.level,s.claimed_milestones,s.peak_force,s.catalog_revision,w.balance,d.valid_until
            FROM characters c LEFT JOIN campaign_state s ON s.character_id=c.id
            LEFT JOIN campaign_daily_windows d ON d.character_id=c.id
            LEFT JOIN wallet_balances w ON w.character_id=c.id AND w.currency_id='execution'
            WHERE c.account_id=$account
            """,("$account",account));
        long owner;
        CampaignSnapshot snapshot;
        using (var row=header.ExecuteReader())
        {
            if (!row.Read()) throw new GameFault(404,"missing_character");
            owner=row.GetInt64(0);
            long? until=row.IsDBNull(7) ? null : GameCalendar.Boundary(now);
            if (until is long boundary && (row.GetInt64(7)>boundary || row.IsDBNull(5)))
                throw new GameFault(409,"campaign_window_mismatch");
            snapshot=new(row.GetInt64(1),row.GetInt32(2),row.IsDBNull(3) ? null : row.GetInt32(3),
                row.IsDBNull(4) ? null : row.GetInt64(4),row.IsDBNull(5) ? null : row.GetString(5),[],[])
                {Execution=row.IsDBNull(6) ? null : row.GetInt64(6),DailyUntil=until,ServerTime=now};
        }
        if (sweepItemId is >0)
        {
            // A timed lot alone cannot establish usable stock without its spend policy.
            using var stock=Command(db,tx,"""
                SELECT CASE WHEN EXISTS(SELECT 1 FROM inventory_stacks
                    WHERE character_id=$id AND item_template_id=$ticket AND quantity>0) THEN 1
                    WHEN EXISTS(SELECT 1 FROM inventory_lots
                    WHERE character_id=$id AND item_template_id=$ticket AND quantity>0) THEN NULL ELSE 0 END
                """,("$id",owner),("$ticket",sweepItemId));
            snapshot=snapshot with {HasSweepTicket=stock.ExecuteScalar() is long count ? count>0 : null};
        }
        using var chapters=Command(db,tx,"SELECT chapter_id,passed FROM campaign_chapters WHERE character_id=$id",
            ("$id",owner));
        using (var rows=chapters.ExecuteReader())
            while (rows.Read()) snapshot.Passed.Add(rows.GetInt32(0),rows.GetInt32(1));
        // Only explicitly managed characters get a default when the counter is absent.
        using var counters=Command(db,tx,"""
            SELECT stage_id,chapter_id,resets,passes,valid_until FROM campaign_attempts
            WHERE character_id=$id AND valid_until>$now
            """,("$id",owner),("$now",now));
        using (var rows=counters.ExecuteReader())
            while (rows.Read())
            {
                if (snapshot.DailyUntil is long expiry && rows.GetInt64(4)!=expiry)
                    throw new GameFault(409,"campaign_window_mismatch");
                snapshot.Attempts.Add(rows.GetInt32(0),new(rows.GetInt32(1),rows.GetInt32(2),rows.GetInt32(3)));
            }
        using var best=Command(db,tx,"""
            SELECT stage_id,chapter_id,best_stars,best_bits,config_revision
            FROM campaign_victories v WHERE character_id=$id AND owner_revision=(
                SELECT max(owner_revision) FROM campaign_victories
                WHERE character_id=$id AND stage_id=v.stage_id)
            """,("$id",owner));
        using (var rows=best.ExecuteReader())
            while (rows.Read()) snapshot.Best.Add(rows.GetInt32(0),new(rows.GetInt32(1),rows.GetInt32(2),
                rows.GetInt32(3),rows.GetString(4)));
        return snapshot;
    }
}
