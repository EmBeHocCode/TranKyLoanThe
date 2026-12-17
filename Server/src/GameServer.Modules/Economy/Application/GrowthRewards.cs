using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Economy;

public sealed class GrowthRewards(AssetCatalog assets, ConfigCatalog unlocks, SqliteRewardRepository repository,
    RewardSettlement settlement, string? serverOpenTime, TimeProvider? clock=null)
{
    private const string MissingTime="server_open_time_unverified";

    private (GrowthCatalog Catalog, int Gate, bool? After, string Revision,HashSet<int> Delayed) Policy()
    {
        var (revision,catalog)=assets.Growth() ?? throw new GameFault(503,"growth_unverified");
        var gate=unlocks.FindUnlock(catalog.Rules.NodeId);
        if (gate is not { RequiredLevel:int level, RequiredStage:null, RequiredVip:null })
            throw new GameFault(503,"growth_gate_unverified");
        var cutoff=catalog.Rules.Cutoff;
        // UserData.checkActRewardIsChange compares YYMMDDhhmmss and uses strict >.
        // A missing time does not select the earlier rewards by default.
        bool? after=cutoff=="" ? false : AssetCatalog.ValidTime(serverOpenTime)
            ? string.CompareOrdinal(serverOpenTime![2..],cutoff[2..])>0 : null;
        var direct=assets.DirectUse();
        var delayed=direct?.Rules.Values.Where(r=>r.DelayDays!=null && catalog.Items.ContainsKey(r.TemplateId))
            .Select(r=>r.TemplateId).ToHashSet()??[];
        string timing=delayed.Count==0 ? "" : "/"+direct?.Revision;
        var policy=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{revision}/{gate.Revision}/{after?.ToString()??"unverified"}{timing}")));
        return (catalog,level,after,policy,delayed);
    }

    public GrowthView Read(string account)
    {
        var (catalog,gate,after,revision,delayed)=Policy();
        long now=(clock??TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();
        var owner=repository.GrowthState(account);
        if (owner.Level<gate) throw new GameFault(409,"growth_locked");
        var entries=new List<GrowthEntry>();
        foreach (var row in catalog.Rules.Rows)
        {
            if (owner.Level<row.OpenLevel) continue;
            bool claimed=owner.Claimed.Contains(row.Level);
            // ActivityGrowUpItem filters by open_lv, while ActivityGrowUpCell
            // selects an entire ordered reward array. Never mix the two variants.
            bool unknown=after==null && (row.RewardAfter==null || !row.Reward.SequenceEqual(row.RewardAfter));
            var rewards=unknown ? [] : after==true ? row.RewardAfter! : row.Reward;
            var payout=unknown ? null : Resolve(catalog,rewards,claimed ? [] : owner.Frames);
            bool expired=payout?.Any(p=>p.ExpireTime<now)==true;
            bool supported=after!=null && payout!=null && !expired && Bundle(catalog,payout,delayed)!=null;
            var status=claimed ? "claimed" : owner.Level<row.Level ? "level_locked" : after==null ? MissingTime :
                expired ? "item_expired" : supported ? "ready" : "growth_reward_unsupported";
            entries.Add(new(row.Id,row.Level,claimed,status=="ready",supported,payout??rewards,status,unknown));
        }
        return new(owner.Revision,revision,catalog.Rules.Rows.All(r=>owner.Claimed.Contains(r.Level)),
            entries.OrderBy(r=>r.Claimed).ThenBy(r=>r.Id).ToArray()) {BlockReason=after==null ? MissingTime : null};
    }

    public GrowthReceipt Claim(string account, ClaimGrowth request)
    {
        if (request.Level<=0 || request.Revision<1 || request.ConfigRevision?.Length!=64)
            throw new GameFault(400,"invalid_growth_claim");
        var (catalog,gate,after,revision,delayed)=Policy();
        if (after==null) throw new GameFault(503,MissingTime);
        if (request.ConfigRevision!=revision) throw new GameFault(409,"catalog_changed");
        var owner=repository.GrowthState(account);
        if (owner.Level<gate) throw new GameFault(409,"growth_locked");
        var rule=catalog.Rules.Rows.SingleOrDefault(r=>r.Level==request.Level)
            ?? throw new GameFault(404,"unknown_growth_level");
        if (owner.Claimed.Contains(rule.Level)) throw new GameFault(409,"already_claimed");
        var min=Math.Max(gate,Math.Max(rule.Level,rule.OpenLevel));
        if (owner.Level<min) throw new GameFault(409,"level_locked");
        // The same revision is checked again under the write lock by settlement.
        if (owner.Revision!=request.Revision) throw new GameFault(409,"stale_profile");
        var payout=Resolve(catalog,after.Value ? rule.RewardAfter! : rule.Reward,owner.Frames)
            ?? throw new GameFault(409,"growth_reward_unsupported");
        var bundle=Bundle(catalog,payout,delayed)
            ?? throw new GameFault(409,"growth_reward_unsupported");
        var origin=new RewardOrigin("grow_up",rule.Level.ToString(CultureInfo.InvariantCulture),"once");
        if (!settlement.Grant(owner.Id,origin,bundle,new(account,request.Revision,min)))
            throw new GameFault(409,"already_claimed");
        return new(request.Revision+1,rule.Level);
    }

    // RewardManager.ITWM_HEAD_FRAME -> UserData.addActHeadFrameId. A duplicate
    // becomes recycle_item, never a second entitlement or a partial payment.
    private static GrowthPrize[]? Resolve(GrowthCatalog catalog,GrowthPrize[] prizes,HashSet<int> owned)
    {
        if (!prizes.Any(p=>p.Type==35)) return prizes;
        var resolved=new List<GrowthPrize>();
        foreach (var p in prizes)
        {
            if (p.Type!=35) { resolved.Add(p); continue; }
            var frame=catalog.Rules.ActivityFrames?.SingleOrDefault(f=>f.Id==p.TemplateId);
            if (frame is not {FrameClass:3} || p.Amount!=1) return null;
            if (!owned.Contains(p.TemplateId)) resolved.Add(p);
            else if (frame.Recycle is {Length:>0} recycle) resolved.AddRange(recycle);
            else return null;
        }
        var merged=new List<GrowthPrize>();
        foreach (var group in resolved.GroupBy(p=>(p.Type,p.TemplateId)))
        {
            long count=group.Sum(p=>(long)p.Amount);
            if (group.Select(p=>p.ExpireTime).Distinct().Count()!=1) return null;
            if (count>int.MaxValue) return null;
            merged.Add(group.First() with {Amount=(int)count});
        }
        return merged.ToArray();
    }

    // PriceTypeConst. Never grant a subset of a mixed unsupported reward.
    private static RewardBundle? Bundle(GrowthCatalog catalog, GrowthPrize[] rewards,HashSet<int> delayed)
    {
        var money=new List<CurrencyCredit>();
        var stacks=new List<ItemStack>();
        var owned=new List<OwnedCredit>();
        foreach (var prize in rewards)
        {
            switch(prize.Type)
            {
                case 1 or 2 or 14 when prize.TemplateId==0:
                    money.Add(new(prize.Type switch {1=>"copper",2=>"gold",_=>"execution"},prize.Amount));
                    break;
                case 4 when catalog.Items.TryGetValue(prize.TemplateId,out var kind):
                    if (kind=="equipment") owned.Add(new(kind,prize.TemplateId,prize.Amount,InitialLevel:prize.InitialLevel));
                    else stacks.Add(new(prize.TemplateId,prize.Amount,ExpireTime:prize.ExpireTime,
                        TrackAcquisition:delayed.Contains(prize.TemplateId)));
                    break;
                case 5: owned.Add(new("hero",prize.TemplateId,prize.Amount,prize.PrototypeId)); break;
                case 35: owned.Add(new("frame",prize.TemplateId,1)); break;
                default: return null;
            }
        }
        return new(money,stacks,owned);
    }
}
