using System.Text.Json.Serialization;

namespace TranKyLoanThe.GameServer.Protocol;

public sealed record BagPrice(int Until, [property:JsonRequired] int Gold);
public sealed record BagRule(int Id, int Base, int Step, [property:JsonRequired] int Limit,
    [property:JsonRequired] int VipBonus, BagPrice[] Prices)
{
    public string Kind => Id switch { 1 => "hero", 2 => "equipment", _ => throw new InvalidDataException() };

    // HerosData.getMaxNum and BagData.getGridMaxNum. Only Dev VIP 0 is projected.
    public int Capacity(int purchases) => checked(Base + Step * purchases + VipBonus);

    // BaseBagPanel.getCurrentOpenGridGold uses a strict upper bound, in source order.
    public int? Price(int purchases) => purchases < Limit
        ? Prices.FirstOrDefault(p => purchases < p.Until)?.Gold : null;
}

public sealed record BagPolicy(string Revision, IReadOnlyList<BagRule> Rules);
public sealed record BagQuote(string Bag, int Capacity, int Purchases, int Step, int Limit, int? Gold,
    string PolicyRevision);
public sealed record ExpandBag(string Bag, [property:JsonRequired] int Purchases, long Revision, string PolicyRevision, Guid RequestId);
public sealed record ExpansionResult(long Revision, string Bag, int Purchases, int Capacity, int GoldSpent, long GoldAfter);
