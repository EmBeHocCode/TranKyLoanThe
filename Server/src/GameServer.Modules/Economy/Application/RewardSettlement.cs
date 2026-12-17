using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Configuration;
using TranKyLoanThe.GameServer.Core;

namespace TranKyLoanThe.GameServer.Modules.Economy;

public sealed class RewardSettlement(SqliteRewardRepository repository,AssetCatalog? catalog=null)
{
    // Internal settlement for gameplay handlers with validated catalog data.
    // New grants and all ledger/balance updates commit together.
    public bool Grant(long characterId, RewardOrigin origin, RewardBundle reward, RewardCondition? condition=null)
    {
        if (string.IsNullOrWhiteSpace(origin.Kind) || string.IsNullOrWhiteSpace(origin.Key)
            || string.IsNullOrWhiteSpace(origin.Period))
            throw new ArgumentException("A reward requires a kind, source key and period.", nameof(origin));

        var balances = reward.Currencies.OrderBy(x => x.Currency, StringComparer.Ordinal).ToArray();
        var items = reward.Items.OrderBy(x => x.TemplateId).ToArray();
        var assets = (reward.Assets ?? []).OrderBy(a => a.Kind,StringComparer.Ordinal).ThenBy(a => a.TemplateId).ToArray();
        var wardrobe=new List<WardrobeCredit>();
        if (reward.FashionIds is {Count:>0} ids)
        {
            var policy=catalog?.Wardrobe()??throw new GameFault(409,"wardrobe_unavailable");
            foreach (var id in ids.Order())
            {
                if (!policy.Outfits.TryGetValue(id,out var rule) || rule.BuiltIn || wardrobe.Any(w=>w.FashionId==id))
                    throw new GameFault(409,"invalid_fashion_reward");
                wardrobe.Add(new(id,rule.Seconds,policy.Revision));
            }
        }
        if (balances.Length + items.Length + assets.Length + wardrobe.Count == 0
            || assets.Any(a => a.Kind is not ("hero" or "equipment" or "frame") || a.TemplateId <= 0
                || a.Count is < 1 or > 1000 || (a.Kind == "frame" && a.Count != 1)
                || (a.InitialLevel!=null && (a.Kind!="equipment" || a.InitialLevel<0))
                || (a.Kind == "hero" ? a.PrototypeId is not > 0 : a.PrototypeId != null))
            || assets.Select(a => (a.Kind,a.TemplateId)).Distinct().Count() != assets.Length
            || balances.Any(x => x.Currency is not ("gold" or "copper" or "execution") || x.Amount <= 0)
            || balances.Select(x => x.Currency).Distinct(StringComparer.Ordinal).Count() != balances.Length
            || items.Any(x => x.TemplateId <= 0 || x.Quantity <= 0 || x.LotId!=null || x.AcquiredAt!=null ||
                x.ExpireTime is <=0 or >253402300799)
            || items.Select(x => x.TemplateId).Distinct().Count() != items.Length)
            throw new ArgumentException("Invalid reward bundle.", nameof(reward));

        // Preserve all pre-existing grant hashes across the additive V4 migration.
        var bytes = wardrobe.Count>0 ? JsonSerializer.SerializeToUtf8Bytes(new { balances,items,assets,wardrobe })
            : assets.Length == 0 ? JsonSerializer.SerializeToUtf8Bytes(new { balances, items })
            : JsonSerializer.SerializeToUtf8Bytes(new { balances, items, assets });
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        return repository.Commit(characterId, origin, balances, items, hash, assets,condition,wardrobe);
    }
}
