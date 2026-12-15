using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.IntegrationTests;

public class LoopbackProfileTests
{
    [Fact]
    public async Task LocalHttpProfileAndFormationUseTheAuthenticatedAccount()
    {
        string? address = Environment.GetEnvironmentVariable("TRANKY_TEST_URL");
        Assert.True(Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.Scheme == "http" && uri.Host == "127.0.0.1",
            "Start a dedicated LocalDev HTTP fixture and set TRANKY_TEST_URL to its IPv4 loopback address.");

        using var http = new HttpClient(new HttpClientHandler { UseProxy = false })
            { BaseAddress = uri!, Timeout = TimeSpan.FromSeconds(5) };
        string username = "test_" + Guid.NewGuid().ToString("N")[..12];
        string password = Guid.NewGuid().ToString("N");
        using var challenge = await http.GetAsync("api/local-dev/v1/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, challenge.StatusCode);
        using var signup = await http.PostAsJsonAsync("api/accounts", new { username, password });
        Assert.Equal(HttpStatusCode.Created, signup.StatusCode);
        using var auth = await http.PostAsJsonAsync("api/sessions", new { username, password });
        auth.EnsureSuccessStatusCode();
        var login = await auth.Content.ReadFromJsonAsync<JsonElement>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.GetProperty("token").GetString());

        var empty = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/profile");
        Assert.Equal("missing", empty.GetProperty("status").GetString());
        using var create = await http.PostAsJsonAsync("api/local-dev/v1/profile", new { templateId = 1, name = username[5..11] });
        create.EnsureSuccessStatusCode();
        var source = await create.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, source.GetProperty("formation_slot").ValueKind);
        var roster = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/roster");
        var starter = Assert.Single(roster.GetProperty("heroes").EnumerateArray());
        Assert.True(starter.GetProperty("isMain").GetBoolean());
        Assert.Equal(1, starter.GetProperty("prototypeId").GetInt32());
        Assert.Equal(0, starter.GetProperty("evolveStep").GetInt32());
        Assert.Equal(JsonValueKind.Null,starter.GetProperty("slot").ValueKind);
        using var foreign = await http.PutAsJsonAsync("api/local-dev/v1/formation", new
            { slot = 1, revision = 1, heroId = starter.GetProperty("id").GetInt64() + 10000 });
        Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);

        var wallet = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/wallet");
        Assert.Equal(100,wallet.GetProperty("balances").GetProperty("execution").GetInt32());
        var inventory = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/inventory");
        Assert.Empty(inventory.GetProperty("items").EnumerateArray());
        var slots = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/formation/slots");
        Assert.Equal(6,slots.GetProperty("slots").GetArrayLength());
        Assert.True(slots.GetProperty("canReplace").GetBoolean());
        Assert.True(slots.GetProperty("slots")[1].GetProperty("unlocked").GetBoolean());
        Assert.False(slots.GetProperty("slots")[2].GetProperty("unlocked").GetBoolean());
        using var blockedSwap = await http.PostAsJsonAsync("api/local-dev/v1/formation/swap",
            new { firstSlot = 2, secondSlot = 3, firstHeroId = 11, secondHeroId = 13, revision = 1 });
        Assert.Equal(HttpStatusCode.Conflict,blockedSwap.StatusCode);
        Assert.Equal("slot_locked",(await blockedSwap.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());

        using var save = await http.PutAsJsonAsync("api/local-dev/v1/formation", new { slot = 1, revision = 1 });
        save.EnsureSuccessStatusCode();
        var loaded = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/profile");
        Assert.Equal(source.GetProperty("uid").GetInt64(), loaded.GetProperty("uid").GetInt64());
        Assert.Equal(1, loaded.GetProperty("formation_slot").GetInt32());
        Assert.Equal(2, loaded.GetProperty("revision").GetInt64());
        roster = await http.GetFromJsonAsync<JsonElement>("api/local-dev/v1/roster");
        Assert.Equal(1,Assert.Single(roster.GetProperty("heroes").EnumerateArray()).GetProperty("slot").GetInt32());
        using var prototype = await http.GetAsync("api/roster");
        Assert.Equal(HttpStatusCode.NotFound, prototype.StatusCode);
    }
}
