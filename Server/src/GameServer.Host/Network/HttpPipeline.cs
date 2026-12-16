using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Data.Sqlite;
using TranKyLoanThe.GameServer.Core;

namespace TranKyLoanThe.GameServer.Host;

internal static class HttpPipeline
{
    public static void AddGameNetwork(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(SessionAuthentication.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>(SessionAuthentication.SchemeName, _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("credentials", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 24,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });
    }

    public static void UseGameNetwork(this WebApplication app, HostMode mode)
    {
        var (useLocalDev, allowLan) = mode;
        app.Use(async (context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'; object-src 'none'";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            try { await next(); }
            catch (GameFault fault) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = fault.Status;
                await context.Response.WriteAsJsonAsync(new { error = fault.Code });
            }
            catch (SqliteException error) when (!context.Response.HasStarted && error.SqliteErrorCode is 5 or 6)
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsJsonAsync(new { error = "storage-busy" });
            }
        });
        if (app.Configuration.GetValue<bool>("PreviewUi:Enabled"))
        {
            app.UseDefaultFiles();
            app.UseStaticFiles();
        }
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        if (useLocalDev)
        {
            var revision=app.Services.GetRequiredService<Configuration.AssetCatalog>().ContentRevision;
            app.Use(async (context, next) =>
            {
                string? path = context.Request.Path.Value;
                if (!DevNetwork.IsAllowedPeer(context.Connection.RemoteIpAddress, allowLan, context.Request.IsHttps)
                    || !DevNetwork.IsAllowedRoute(path))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }

                context.Response.Headers.CacheControl = "no-store";
                if (path!="/health" && context.Request.Headers["X-Content-Revision"].ToString()!=(revision??""))
                {
                    context.Response.StatusCode=StatusCodes.Status409Conflict;
                    await context.Response.WriteAsJsonAsync(new {error="content_revision_mismatch"});
                    return;
                }
                if (revision!=null) context.Response.Headers["X-Content-Revision"]=revision;
                await next();
            });

        }
    }
}
