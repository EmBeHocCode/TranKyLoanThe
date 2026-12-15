namespace TranKyLoanThe.GameServer.Protocol;

public sealed record WalletView(IReadOnlyDictionary<string, long> Balances);
public sealed record InventoryView(IReadOnlyList<ItemStack> Items);
public sealed record ItemStack(int TemplateId, long Quantity);
