using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Modules.Economy;

public sealed class GrowthRewards(AssetCatalog assets, ConfigCatalog unlocks, SqliteRewardRepository repository,
    RewardSettlement settlement, string? serverOpenTime)
{
    private (GrowthCatalog Catalog, int Gate, bool After, string Revision) Policy()
    {
        var (revision,catalog)=assets.Growth() ?? throw new GameFault(503,"growth_unverified");
        var gate=unlocks.FindUnlock(catalog.Rules.NodeId);
        if (gate is not { RequiredLevel:int level, RequiredStage:null, RequiredVip:null })
            throw new GameFault(503,"growth_gate_unverified");
        var cutoff=catalog.Rules.Cutoff;
        if (cutoff!="" && !AssetCatalog.ValidTime(serverOpenTime))
            throw new GameFault(503,"server_open_time_unverified");
        // UserData.checkActRewardIsChange compares YYMMDDhhmmss and uses strict >.
        bool after=cutoff!="" && string.CompareOrdinal(serverOpenTime![2..],cutoff[2..])>0;
        var policy=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{revision}/{gate.Revision}/{after}")));
        return (catalog,level,after,policy);
    }

    public GrowthView Read(string account)
    {
        var (catalog,gate,after,revision)=Policy();
        var owner=repository.GrowthState(account);
        if (owner.Level<gate) throw new GameFault(409,"growth_locked");
        var entries=new List<GrowthEntry>();
        foreach (var row in catalog.Rules.Rows)
        {
            if (owner.Level<row.OpenLevel) continue;
            bool claimed=owner.Claimed.Contains(row.Level);
            var rewards=after ? row.RewardAfter! : row.Reward;
            bool supported=Bundle(catalog,rewards)!=null;
            entries.Add(new(row.Id,row.Level,claimed,!claimed && supported && owner.Level>=row.Level,supported,rewards));
        }
        return new(owner.Revision,revision,catalog.Rules.Rows.All(r=>owner.Claimed.Contains(r.Level)),
            entries.OrderBy(r=>r.Claimed).ThenBy(r=>r.Id).ToArray());
    }

    public GrowthReceipt Claim(string account, ClaimGrowth request)
    {
        if (request.Level<=0 || request.Revision<1 || request.ConfigRevision?.Length!=64)
            throw new GameFault(400,"invalid_growth_claim");
        var (catalog,gate,after,revision)=Policy();
        if (request.ConfigRevision!=revision) throw new GameFault(409,"catalog_changed");
        var owner=repository.GrowthState(account);
        if (owner.Level<gate) throw new GameFault(409,"growth_locked");
        var rule=catalog.Rules.Rows.SingleOrDefault(r=>r.Level==request.Level)
            ?? throw new GameFault(404,"unknown_growth_level");
        if (owner.Claimed.Contains(rule.Level)) throw new GameFault(409,"already_claimed");
        var min=Math.Max(gate,Math.Max(rule.Level,rule.OpenLevel));
        if (owner.Level<min) throw new GameFault(409,"level_locked");
        var bundle=Bundle(catalog,after ? rule.RewardAfter! : rule.Reward)
            ?? throw new GameFault(409,"growth_reward_unsupported");
        var origin=new RewardOrigin("grow_up",rule.Level.ToString(CultureInfo.InvariantCulture),"once");
        if (!settlement.Grant(owner.Id,origin,bundle,new(account,request.Revision,min)))
            throw new GameFault(409,"already_claimed");
        return new(request.Revision+1,rule.Level);
    }

    // PriceTypeConst. Never grant a subset of a mixed unsupported reward.
    private static RewardBundle? Bundle(GrowthCatalog catalog, GrowthPrize[] rewards)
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
                    else stacks.Add(new(prize.TemplateId,prize.Amount));
                    break;
                case 5: owned.Add(new("hero",prize.TemplateId,prize.Amount,prize.PrototypeId)); break;
                default: return null;
            }
        }
        return new(money,stacks,owned);
    }
}
