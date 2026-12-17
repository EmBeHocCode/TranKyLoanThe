using System.Net;

namespace TranKyLoanThe.GameServer.Host;

internal static class DevNetwork
{
    public static bool IsValidBinding(Uri binding, bool allowLan)
    {
        if (!allowLan) return binding.Scheme == "http" && binding.Host == "127.0.0.1";
        return binding.Scheme == "https" && IPAddress.TryParse(binding.Host, out var ip) && IsPrivateIpv4(ip);
    }

    public static bool IsAllowedPeer(IPAddress? address, bool allowLan, bool https) =>
        address is not null && (IPAddress.IsLoopback(address) || (allowLan && https && IsPrivateIpv4(address)));

    public static bool IsAllowedRoute(string? path)
    {
        const string unlocks = "/api/local-dev/v1/config/unlocks/";
        const string slots = "/api/local-dev/v1/formation/slots";
        const string replay = "/api/local-dev/v1/campaign/replays/";
        return path is "/health" or "/api/accounts" or "/api/sessions" or "/api/sessions/current"
            or "/api/sessions/device" or "/api/sessions/resume"
            or "/api/local-dev/v1/updates/manifest" or "/api/local-dev/v1/updates/file"
            or "/api/local-dev/v1/profile" or "/api/local-dev/v1/profile/name"
            or "/api/local-dev/v1/profile/execution"
            or "/api/local-dev/v1/shop/execution"
            or "/api/local-dev/v1/profile/head-frame" or "/api/local-dev/v1/profile/fashion"
            or "/api/local-dev/v1/profile/bright-book" or "/api/local-dev/v1/profile/fashion/strength"
            or "/api/local-dev/v1/inventory/bag"
            or "/api/local-dev/v1/formation/snapshot"
            or "/api/local-dev/v1/campaign" or "/api/local-dev/v1/campaign/claim"
            or "/api/local-dev/v1/formation/remove" or "/api/local-dev/v1/inventory/owned"
            or "/api/local-dev/v1/inventory/compose" or "/api/local-dev/v1/inventory/use"
            or "/api/local-dev/v1/inventory/expand" or "/api/local-dev/v1/inventory/sell"
            or "/api/local-dev/v1/inventory/open-boxes"
            or "/api/local-dev/v1/growth" or "/api/local-dev/v1/growth/claim"
            or "/api/local-dev/v1/recruitment"
            or "/api/local-dev/v1/equipment/change"
            or "/api/local-dev/v1/equipment/reinforcement"
            or "/api/local-dev/v1/equipment/refinement"
            or "/api/local-dev/v1/roster/level-check"
            or "/api/local-dev/v1/roster/materials"
            or "/api/local-dev/v1/roster/level-up"
            or "/api/local-dev/v1/roster/evolution"
            or "/api/local-dev/v1/formation" or "/api/local-dev/v1/roster"
            or "/api/local-dev/v1/formation/swap" or "/api/local-dev/v1/formation/lineup"
            or "/api/local-dev/v1/wallet" or "/api/local-dev/v1/inventory"
            || (path?.Length==replay.Length+36 && path.StartsWith(replay,StringComparison.Ordinal)
                && Guid.TryParseExact(path.AsSpan(replay.Length),"D",out var battle) && battle!=Guid.Empty)
            || HasPositiveId(path,"/api/local-dev/v1/campaign/victories/")
            || HasPositiveId(path,"/api/local-dev/v1/campaign/opponents/")
            || HasPositiveId(path,"/api/local-dev/v1/campaign/deployment/")
            || path == slots || HasPositiveId(path, slots + "/") || HasPositiveId(path, unlocks);
    }

    private static bool HasPositiveId(string? path, string prefix) =>
        path?.StartsWith(prefix, StringComparison.Ordinal) == true &&
        int.TryParse(path.AsSpan(prefix.Length), out int id) && id > 0;

    private static bool IsPrivateIpv4(IPAddress address)
    {
        var bytes = (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).GetAddressBytes();
        return bytes is [10, _, _, _] or [172, >= 16 and <= 31, _, _] or [192, 168, _, _];
    }
}
