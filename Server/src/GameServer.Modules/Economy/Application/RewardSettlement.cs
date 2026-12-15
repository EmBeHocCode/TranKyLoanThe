using System.Security.Cryptography;
using System.Text.Json;
using TranKyLoanThe.GameServer.Persistence;

namespace TranKyLoanThe.GameServer.Modules.Economy;

public sealed class RewardSettlement(SqliteRewardRepository repository)
{
    // Internal settlement for gameplay handlers with validated catalog data.
    // New grants and all ledger/balance updates commit together.
    public bool Grant(long characterId, RewardOrigin origin, RewardBundle reward)
    {
        if (string.IsNullOrWhiteSpace(origin.Kind) || string.IsNullOrWhiteSpace(origin.Key)
            || string.IsNullOrWhiteSpace(origin.Period))
            throw new ArgumentException("A reward requires a kind, source key and period.", nameof(origin));

        var balances = reward.Currencies.OrderBy(x => x.Currency, StringComparer.Ordinal).ToArray();
        var items = reward.Items.OrderBy(x => x.TemplateId).ToArray();
        if (balances.Length + items.Length == 0
            || balances.Any(x => x.Currency is not ("gold" or "copper" or "execution") || x.Amount <= 0)
            || balances.Select(x => x.Currency).Distinct(StringComparer.Ordinal).Count() != balances.Length
            || items.Any(x => x.TemplateId <= 0 || x.Quantity <= 0)
            || items.Select(x => x.TemplateId).Distinct().Count() != items.Length)
            throw new ArgumentException("Invalid reward bundle.", nameof(reward));

        var hash = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { balances, items })));
        return repository.Commit(characterId, origin, balances, items, hash);
    }
}
