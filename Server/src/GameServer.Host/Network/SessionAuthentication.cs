using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

using TranKyLoanThe.GameServer.Modules.Account;

namespace TranKyLoanThe.GameServer.Host;

internal sealed class SessionAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AccountService store) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "GameSession";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = ReadToken(Request);
        if (token == null) return Task.FromResult(AuthenticateResult.NoResult());
        var playerId = store.Authenticate(token);
        if (playerId == null) return Task.FromResult(AuthenticateResult.Fail("Unknown or expired session."));

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, playerId)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    public static string? ReadToken(HttpRequest request)
    {
        var values = request.Headers.Authorization;
        if (values.Count != 1 || !AuthenticationHeaderValue.TryParse(values[0], out var header)
            || !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || header.Parameter is not { Length: 64 } token || !token.All(Uri.IsHexDigit))
            return null;
        return token;
    }
}
