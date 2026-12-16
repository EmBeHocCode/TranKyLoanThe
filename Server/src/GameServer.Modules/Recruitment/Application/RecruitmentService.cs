using System.Text.Json.Serialization;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;

namespace TranKyLoanThe.GameServer.Modules.Recruitment;

public sealed record RecruitmentDisplay(int FreeRemaining,bool FreeAvailable,long CooldownLeft,long RecoveryLeft,
    int BeforeMilestone,int DisplayQuality);
public sealed record DrawHint(string Kind,int TemplateId,int Required,
    [property:JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal Owned,bool Enough);
public sealed record RecruitmentView(int PoolId,int MultiCount,string Status,long? CounterRevision,RecruitmentDisplay? Display)
{
    public DrawHint? Single { get; init; }
    public DrawHint? Multi { get; init; }
    public DrawHint? IfFirstDiscount { get; init; }
}
public sealed record RecruitmentSnapshot(long Revision,string ConfigRevision,long ServerTime,RecruitmentView[] Pools)
{
    public bool DrawSupported => false;
}

public sealed class RecruitmentService(SqliteRecruitmentReader reader,AssetCatalog catalog,TimeProvider? clock=null)
{
    public RecruitmentSnapshot Read(string account)
    {
        var policy=catalog.Recruitment();
        var prices=policy?.Rules.Costs??[];
        var materials=prices.SelectMany(c=>new[]{c.Single.Item,c.Single.Token,c.Multi.Item,c.Multi.Token,c.Multi.FirstToken})
            .OfType<DrawMaterial>().Select(m=>m.TemplateId);
        var (revision,counters,owned)=reader.Read(account,materials);
        if (policy==null) throw new GameFault(503,"recruitment_unverified");
        string counterRevision=policy.CounterRevision;
        long now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        RecruitmentView View(RecruitmentPool pool)
        {
            if (!counters.TryGetValue(pool.Id,out var counter))
                return new(pool.Id,pool.MultiCount,"counter_unverified",null,null);
            if (counterRevision!=counter.ConfigRevision)
                return new(pool.Id,pool.MultiCount,"catalog_changed",null,null);
            if (counter.LastFree>now || counter.LastRecovery>now)
                return new(pool.Id,pool.MultiCount,"clock_mismatch",null,null);
            var display=Evaluate(pool,policy.Rules.CooldownReduction!.Value,counter,now);
            var view=new RecruitmentView(pool.Id,pool.MultiCount,"read_only",counter.Revision,display);
            var price=prices.SingleOrDefault(c=>c.PoolId==pool.Id);
            if (price==null) return view;
            // Only the single draw can be free. The first multi flag is not
            // established by draw count, so expose the alternative conditionally.
            var multi=Hint(price.Multi,owned);
            return view with {
                Single=display.FreeAvailable ? null : Hint(price.Single,owned),
                Multi=multi,
                IfFirstDiscount=multi.Kind=="token" && price.FirstDiscount==true
                    ? Hint(price.Multi with {Token=price.Multi.FirstToken},owned) : null
            };
        }
        return new(revision,policy.Revision,now,policy.Rules.Pools.Select(View).ToArray());
    }

    private static DrawHint Hint(DrawCost cost,Dictionary<int,decimal> owned)
    {
        var item=cost.Item;
        if (item!=null && (owned[item.TemplateId]>=item.Quantity || cost.Token==null))
            return new("item",item.TemplateId,item.Quantity,owned[item.TemplateId],owned[item.TemplateId]>=item.Quantity);
        var token=cost.Token!;
        return new("token",token.TemplateId,token.Quantity,owned[token.TemplateId],owned[token.TemplateId]>=token.Quantity);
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
