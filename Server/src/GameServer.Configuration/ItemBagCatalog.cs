using System.Security.Cryptography;
using System.Text.Json;

namespace TranKyLoanThe.GameServer.Configuration;

// ItemFactory.getItemTypeByTid and BagData.getBagByItemType, baseline 1.4.4199.
// Only template routing is known here. The Cocos reader owns display data.
public static class ItemBagCatalog
{
    private static readonly (int LowerExclusive, int UpperInclusive, string Table)[] Ranges =
    [
        (10000, 20000, "item_normal"),
        (20000, 30000, "item_direct"),
        (30000, 40000, "item_randgift"),
        (1100000, 1200000, "item_godarm_gem")
    ];

    public static string Revision { get; } = Convert.ToHexStringLower(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(Ranges.Select(range =>
            new { range.LowerExclusive, range.UpperInclusive, range.Table }))));

    public static string? TableFor(int templateId)
    {
        foreach (var range in Ranges)
            if (templateId > range.LowerExclusive && templateId <= range.UpperInclusive)
                return range.Table;
        return null;
    }
}
