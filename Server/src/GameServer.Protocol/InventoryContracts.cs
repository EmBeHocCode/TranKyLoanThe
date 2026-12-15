namespace TranKyLoanThe.GameServer.Protocol;

public sealed record WalletView(IReadOnlyDictionary<string, long> Balances);
public sealed record InventoryView(IReadOnlyList<ItemStack> Items);
public sealed record ItemStack(int TemplateId, long Quantity);
public sealed record BagStack(int TemplateId, long Quantity, string Table);
public sealed record ItemBagView(IReadOnlyList<BagStack> Items, int OtherStacks, string ConfigRevision);
