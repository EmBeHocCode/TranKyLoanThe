using TranKyLoanThe.GameServer.Host;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});
if (builder.Configuration["SettingsFile"] is { Length: > 0 } settings)
    builder.Configuration.AddJsonFile(Path.GetFullPath(settings), optional: false, reloadOnChange: false)
        .AddEnvironmentVariables().AddCommandLine(args);

var mode = HostBootstrap.Configure(builder);
var app = builder.Build();

app.UseGameNetwork(mode);
app.MapGet("/health", () => Results.Ok(new { status = "ready", game = "trankyloan-the",
    rules = mode.UseLocalDev ? "local-dev" : "arena-1" }));

app.MapAccounts(mode.UseLocalDev);
if (mode.UseLocalDev)
{
    app.MapLocalProfiles();
    app.MapClientUpdates();
}
else
    app.MapPreview();

app.Run();
