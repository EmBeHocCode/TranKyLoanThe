using TranKyLoanThe.GameServer.Core;
using Microsoft.Data.Sqlite;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record CampaignAttempts(int ChapterId, int Resets, int Passes);
public sealed record CampaignSnapshot(long Revision, int Level, int? Claimed, long? PeakForce,
    string? CatalogRevision, Dictionary<int,int> Passed, Dictionary<int,CampaignAttempts> Attempts);

public sealed class SqliteCampaignReader(SqliteDatabase database, TimeProvider? clock=null)
{
    public CampaignSnapshot Read(string account)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:true);
        var result=Read(db,tx,account,clock??TimeProvider.System);
        tx.Commit();
        return result;
    }

    internal static CampaignSnapshot Read(SqliteConnection db,SqliteTransaction tx,string account, TimeProvider time)
    {
        using var header=Command(db,tx,"""
            SELECT c.id,c.revision,c.level,s.claimed_milestones,s.peak_force,s.catalog_revision
            FROM characters c LEFT JOIN campaign_state s ON s.character_id=c.id
            WHERE c.account_id=$account
            """,("$account",account));
        long owner;
        CampaignSnapshot snapshot;
        using (var row=header.ExecuteReader())
        {
            if (!row.Read()) throw new GameFault(404,"missing_character");
            owner=row.GetInt64(0);
            snapshot=new(row.GetInt64(1),row.GetInt32(2),row.IsDBNull(3) ? null : row.GetInt32(3),
                row.IsDBNull(4) ? null : row.GetInt64(4),row.IsDBNull(5) ? null : row.GetString(5),[],[]);
        }
        using var chapters=Command(db,tx,"SELECT chapter_id,passed FROM campaign_chapters WHERE character_id=$id",
            ("$id",owner));
        using (var rows=chapters.ExecuteReader())
            while (rows.Read()) snapshot.Passed.Add(rows.GetInt32(0),rows.GetInt32(1));
        // A missing or expired counter is unknown. Do not fabricate a fresh daily quota.
        using var counters=Command(db,tx,"""
            SELECT stage_id,chapter_id,resets,passes FROM campaign_attempts
            WHERE character_id=$id AND valid_until>$now
            """,("$id",owner),("$now",time.GetUtcNow().ToUnixTimeSeconds()));
        using (var rows=counters.ExecuteReader())
            while (rows.Read()) snapshot.Attempts.Add(rows.GetInt32(0),
                new(rows.GetInt32(1),rows.GetInt32(2),rows.GetInt32(3)));
        return snapshot;
    }
}
