using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Protocol;
using static TranKyLoanThe.GameServer.Persistence.SqliteDatabase;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record ExecutionPolicy(string Revision,int Interval,IReadOnlyList<(int Level,int Limit)> Limits)
{
    // UserData.excuLimit uses the first inclusive upper bound, then the last row.
    public int Limit(int level)
    {
        foreach (var row in Limits) if (level<=row.Level) return row.Limit;
        return Limits[^1].Limit;
    }
}

public sealed class SqliteExecutionClock(SqliteDatabase database,ExecutionPolicy? policy=null)
{
    public bool Enabled => policy!=null;

    public LocalProfile? Read(string account,TimeProvider time)
    {
        using var db=database.Open();
        using var tx=db.BeginTransaction(deferred:!Enabled);
        var result=ReadProfile(db,tx,account,time);
        tx.Commit();
        return result;
    }

    internal LocalProfile? ReadProfile(SqliteConnection db,SqliteTransaction tx,string account,TimeProvider time)
    {
        long now=time.GetUtcNow().ToUnixTimeSeconds();
        var tick=Settle(db,tx,account,now);
        var profile=SqliteCharacterRepository.Read(db,tx,account);
        if (profile==null || policy==null || tick==null) return profile;
        return profile with {ExecutionTick=tick,ExecutionLimit=policy.Limit(profile.Level),
            ExecutionServerTime=now,ExecutionInterval=policy.Interval,ExecutionRevision=policy.Revision};
    }

    internal LocalProfile WithClock(SqliteConnection db,SqliteTransaction tx,LocalProfile profile,TimeProvider time)
    {
        if (policy==null) return profile;
        using var query=Command(db,tx,
            "SELECT last_tick FROM execution_clock WHERE character_id=$id AND config_revision=$rev",
            ("$id",profile.Uid),("$rev",policy.Revision));
        return query.ExecuteScalar() is long tick
            ? profile with {ExecutionTick=tick,ExecutionLimit=policy.Limit(profile.Level),
                ExecutionServerTime=time.GetUtcNow().ToUnixTimeSeconds(),ExecutionInterval=policy.Interval,
                ExecutionRevision=policy.Revision}
            : profile;
    }

    // Call under the same immediate transaction as the spend or the returned
    // snapshot. Victories and item spends already advance the owner revision on success.
    internal long? Settle(SqliteConnection db,SqliteTransaction tx,string account,long now,bool revisionHandledByCaller=false)
    {
        if (policy==null) return null;
        using var read=Command(db,tx,"""
            SELECT c.id,c.level,w.balance,t.last_tick,t.config_revision FROM characters c
            JOIN wallet_balances w ON w.character_id=c.id AND w.currency_id='execution'
            LEFT JOIN execution_clock t ON t.character_id=c.id WHERE c.account_id=$account
            """,("$account",account));
        long id,balance,tick;
        int limit;
        bool start;
        using (var row=read.ExecuteReader())
        {
            if (!row.Read()) return null;
            id=row.GetInt64(0);
            limit=policy.Limit(row.GetInt32(1));
            balance=row.GetInt64(2);
            start=row.IsDBNull(3) || row.GetString(4)!=policy.Revision;
            tick=start ? now : row.GetInt64(3);
        }
        // UserData.initExecutionTime advances all complete ticks, even at or
        // above the cap. Keep the remainder and never replay time on clock rollback.
        long elapsed=Math.Max(0,now-tick)/policy.Interval;
        if (!start && elapsed==0) return tick;
        tick+=elapsed*policy.Interval;
        long gain=balance>=limit ? 0 : Math.Min(limit-balance,elapsed);
        Execute(db,tx,"""
            INSERT INTO execution_clock(character_id,last_tick,config_revision) VALUES($id,$tick,$revision)
            ON CONFLICT(character_id) DO UPDATE SET last_tick=excluded.last_tick,config_revision=excluded.config_revision
            """,("$id",id),("$tick",tick),("$revision",policy.Revision));
        if (gain>0)
        {
            Execute(db,tx,"UPDATE wallet_balances SET balance=balance+$gain WHERE character_id=$id AND currency_id='execution'",
                ("$id",id),("$gain",gain));
            if (!revisionHandledByCaller) Execute(db,tx,"UPDATE characters SET revision=revision+1 WHERE id=$id",("$id",id));
        }
        return tick;
    }
}
