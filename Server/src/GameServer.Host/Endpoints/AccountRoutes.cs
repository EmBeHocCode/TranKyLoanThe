using TranKyLoanThe.GameServer.Modules.Account;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Host;

internal static class AccountRoutes
{
    public static void MapAccounts(this WebApplication app, bool useLocalDev)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapPost("/accounts", (Credentials input, AccountService accounts) =>
        {
            var player = accounts.Register(input, initializePrototypeLineup: !useLocalDev);
            return useLocalDev ? Results.Created("/api/local-dev/v1/profile", new { player.Id })
                : Results.Created("/api/me", player);
        }).AllowAnonymous().RequireRateLimiting("credentials");

        api.MapPost("/sessions", (Credentials input, AccountService accounts) =>
        {
            var session = accounts.Login(input);
            return useLocalDev ? Results.Ok(new { session.Token, session.ExpiresAt }) : Results.Ok(session);
        })
            .AllowAnonymous().RequireRateLimiting("credentials");

        if (useLocalDev)
        {
            api.MapPost("/sessions/device", (Credentials input, AccountService accounts) =>
                Results.Ok(accounts.Remember(input))).AllowAnonymous().RequireRateLimiting("credentials");
            api.MapPost("/sessions/resume", (HttpRequest request, AccountService accounts) =>
                SessionAuthentication.ReadToken(request) is { } device
                    ? Results.Ok(accounts.Resume(device)) : Results.Unauthorized())
                .AllowAnonymous().RequireRateLimiting("credentials");
            api.MapDelete("/sessions/device", (HttpRequest request, AccountService accounts) =>
            {
                if (SessionAuthentication.ReadToken(request) is { } device) accounts.Forget(device);
                return Results.NoContent();
            }).AllowAnonymous().RequireRateLimiting("credentials");
        }

        api.MapDelete("/sessions/current", (HttpRequest request, AccountService accounts) =>
        {
            accounts.Revoke(SessionAuthentication.ReadToken(request)!);
            return Results.NoContent();
        });
    }
}
