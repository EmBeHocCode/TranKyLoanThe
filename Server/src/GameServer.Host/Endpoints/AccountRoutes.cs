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

        api.MapDelete("/sessions/current", (HttpRequest request, AccountService accounts) =>
        {
            accounts.Revoke(SessionAuthentication.ReadToken(request)!);
            return Results.NoContent();
        });
    }
}
