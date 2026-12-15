using System.Security.Claims;
using System.Text.RegularExpressions;
using TranKyLoanThe.GameServer.Battle;
using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Account;
using TranKyLoanThe.GameServer.Persistence;
using TranKyLoanThe.GameServer.Protocol;

namespace TranKyLoanThe.GameServer.Host;

internal static class PreviewRoutes
{
    private const string ClientCookie = "tranky_session";
    private const string EntryServerId = "tran-ky-01";

    public static void MapPreview(this WebApplication app)
    {
        var client = app.MapGroup("/api/client");
        client.MapGet("/servers", (IConfiguration config, HttpResponse response) =>
        {
            response.Headers.CacheControl = "no-store";
            return Results.Ok(new[] { new
            {
                id = EntryServerId,
                name = "Trận Ký 01",
                status = config.GetValue<bool>("Game:Maintenance") ? "maintenance" : "open",
                notice = config["Game:Notice"]
            } });
        });
        client.MapGet("/session", (HttpContext context, SqliteAccountStore db) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var player = ClientPlayer(context.Request, db);
            return player == null ? Results.Unauthorized() : Results.Ok(player);
        });
        client.MapPost("/session/enter", (EnterGameRequest input, HttpContext context, SqliteAccountStore db, IConfiguration config) =>
        {
            RequireClientRequest(context.Request);
            context.Response.Headers.CacheControl = "no-store";
            var player = ClientPlayer(context.Request, db);
            if (player == null) return Results.Unauthorized();
            if (input.ServerId != EntryServerId) throw new GameFault(404, "unknown-game-server");
            if (config.GetValue<bool>("Game:Maintenance")) throw new GameFault(503, "game-maintenance");
            return Results.Ok(player);
        });
        client.MapPut("/session/profile", (RenamePlayerRequest input, HttpContext context, SqliteAccountStore db) =>
        {
            RequireClientRequest(context.Request);
            context.Response.Headers.CacheControl = "no-store";
            var player = ClientPlayer(context.Request, db);
            if (player == null) return Results.Unauthorized();
            var name = input.DisplayName?.Trim() ?? "";
            if (!Regex.IsMatch(name, @"\A[\p{L}\p{M}\p{Nd} _-]{2,24}\z", RegexOptions.CultureInvariant)
                || !name.Any(char.IsLetterOrDigit))
                throw new GameFault(400, "invalid-display-name");
            return Results.Ok(db.RenamePlayer(player.Id, name.Normalize()));
        });
        client.MapPost("/session", (Credentials input, HttpContext context, AccountService accounts) =>
        {
            RequireClientRequest(context.Request);
            var session = accounts.Login(input);
            var previousToken = context.Request.Cookies[ClientCookie];
            if (previousToken is { Length: 64 }) accounts.Revoke(previousToken);
            var cookie = ClientCookieOptions(context.Request);
            cookie.Expires = session.ExpiresAt;
            context.Response.Cookies.Append(ClientCookie, session.Token, cookie);
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(session.Player);
        }).RequireRateLimiting("credentials");
        client.MapDelete("/session", (HttpContext context, SqliteAccountStore db) =>
        {
            RequireClientRequest(context.Request);
            var token = context.Request.Cookies[ClientCookie];
            if (token is { Length: 64 }) db.Revoke(token);
            context.Response.Cookies.Delete(ClientCookie, ClientCookieOptions(context.Request));
            context.Response.Headers.CacheControl = "no-store";
            return Results.NoContent();
        });
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapGet("/me", (ClaimsPrincipal user, SqliteAccountStore db) => Results.Ok(db.GetPlayer(PlayerId(user))));
        api.MapGet("/roster", () => Results.Ok(Roster.Heroes));
        api.MapPut("/lineup", (LineupRequest input, ClaimsPrincipal user, SqliteAccountStore db) =>
        {
            if (!Roster.ValidLineup(input.HeroIds)) throw new GameFault(400, "invalid-lineup");
            return Results.Ok(db.SetLineup(PlayerId(user), input.HeroIds!));
        });

        api.MapPost("/rooms", (ClaimsPrincipal user, SqlitePreviewRooms db) =>
        {
            var room = db.CreateRoom(PlayerId(user));
            return Results.Created($"/api/rooms/{room.Id}", room);
        });
        api.MapPost("/rooms/join", (JoinRequest input, ClaimsPrincipal user, SqlitePreviewRooms db) =>
        {
            if (input.Code?.Trim().ToUpperInvariant() is not { Length: 8 } code || !code.All(Uri.IsHexDigit))
                throw new GameFault(400, "invalid-invite-code");
            return Results.Ok(db.JoinRoom(code, PlayerId(user)));
        });
        api.MapGet("/rooms/{id}", (string id, ClaimsPrincipal user, SqlitePreviewRooms db) =>
            Results.Ok(db.GetRoom(RoomId(id), PlayerId(user))));
        api.MapPost("/rooms/{id}/start", (string id, ClaimsPrincipal user, SqlitePreviewRooms db) =>
            Results.Ok(db.StartRoom(RoomId(id), PlayerId(user))));
    }

    static CookieOptions ClientCookieOptions(HttpRequest request) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/api/client/session"
    };

    static PlayerView? ClientPlayer(HttpRequest request, SqliteAccountStore db)
    {
        var token = request.Cookies[ClientCookie];
        var playerId = token is { Length: 64 } ? db.Authenticate(token) : null;
        return playerId == null ? null : db.GetPlayer(playerId);
    }

    static void RequireClientRequest(HttpRequest request)
    {
        if (request.Headers["X-Tran-Ky-Client"] != "1")
            throw new GameFault(403, "invalid-client-request");
    }

    static string PlayerId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;

    static string RoomId(string id)
    {
        if (!Guid.TryParseExact(id, "N", out var parsed)) throw new GameFault(400, "invalid-room-id");
        return parsed.ToString("N");
    }
}
