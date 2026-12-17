namespace TranKyLoanThe.GameServer.Protocol;

public sealed record Credentials(string? Username, string? Password);
public sealed record EnterGameRequest(string? ServerId);
public sealed record RenamePlayerRequest(string? DisplayName);
public sealed record LineupRequest(string[]? HeroIds);
public sealed record JoinRequest(string? Code);
public sealed record PlayerView(string Id, string Username, int Coins, string[] Lineup,
    string DisplayName, int Level, int Stamina, int StaminaLimit, int Gold);
public sealed record SessionView(string Token, DateTimeOffset ExpiresAt, PlayerView Player);
public sealed record DeviceSession(string Token, DateTimeOffset ExpiresAt, string? DeviceToken);
public sealed record StoredAccount(PlayerView Player, string PasswordHash);
