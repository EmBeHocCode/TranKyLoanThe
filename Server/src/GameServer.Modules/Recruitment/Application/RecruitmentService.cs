using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;

namespace TranKyLoanThe.GameServer.Modules.Recruitment;

public sealed record RecruitmentDisplay(int FreeRemaining,bool FreeAvailable,long CooldownLeft,long RecoveryLeft,
    int BeforeMilestone,int DisplayQuality);
public sealed record RecruitmentView(int PoolId,int MultiCount,string Status,long? CounterRevision,RecruitmentDisplay? Display);
public sealed record RecruitmentSnapshot(long Revision,string ConfigRevision,long ServerTime,RecruitmentView[] Pools)
{
    public bool DrawSupported => false;
}

public sealed class RecruitmentService(SqliteRecruitmentReader reader,AssetCatalog catalog,TimeProvider? clock=null)
{
    public RecruitmentSnapshot Read(string account)
    {
        var (revision,counters)=reader.Read(account);
        var policy=catalog.Recruitment() ?? throw new GameFault(503,"recruitment_unverified");
        long now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        RecruitmentView View(RecruitmentPool pool)
        {
            if (!counters.TryGetValue(pool.Id,out var counter))
                return new(pool.Id,pool.MultiCount,"counter_unverified",null,null);
            if (policy.Revision!=counter.ConfigRevision)
                return new(pool.Id,pool.MultiCount,"catalog_changed",null,null);
            if (counter.LastFree>now || counter.LastRecovery>now)
                return new(pool.Id,pool.MultiCount,"clock_mismatch",null,null);
            return new(pool.Id,pool.MultiCount,"read_only",counter.Revision,
                Evaluate(pool,policy.Rules.CooldownReduction!.Value,counter,now));
        }
        return new(revision,policy.Revision,now,policy.Rules.Pools.Select(View).ToArray());
    }

    // No recovery grant on a timer reaching zero. The authoritative counter
    // still has to be supplied by a verified settlement or reset policy.
    internal static RecruitmentDisplay Evaluate(RecruitmentPool pool,int reduction,RecruitmentCounter counter,long now)
    {
        int limit=pool.FreeLimit!.Value;
        int left=Math.Max(0,limit-counter.UsedFree);
        long cooldown=left>0 && left<limit ? Math.Max(0,pool.Cooldown!.Value-reduction-(now-counter.LastFree)) : 0;
        long recovery=left<limit ? Math.Max(0,pool.Recovery!.Value-(now-counter.LastRecovery)) : 0;
        long next=(long)counter.DrawCount+pool.BaseCount!.Value+1;
        int Distance(int step)=>(int)((step-next%step)%step);
        int nearest=pool.Intervals.MinBy(Distance);
        return new(left,left>0 && cooldown==0,cooldown,recovery,Distance(nearest),nearest==pool.Intervals.Max()?5:4);
    }
}
