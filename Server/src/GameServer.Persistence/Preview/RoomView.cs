using TranKyLoanThe.GameServer.Battle;

namespace TranKyLoanThe.GameServer.Persistence;

public sealed record RoomView(
    string Id, string Code, string State,
    string HostId, string? GuestId, string[] HostLineup, string[]? GuestLineup,
    BattleReplay? Replay, int? HostReward, int? GuestReward);
