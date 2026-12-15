using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.IntegrationTests;

public sealed class CharacterRenameHttpTests
{
    [Fact]
    public async Task FreeRenameRetryAndNextPriceUseServerState()
    {
        var url = Environment.GetEnvironmentVariable("TRANKY_TEST_URL");
        Assert.True(Uri.TryCreate(url,UriKind.Absolute,out var fixture) && fixture.Host == "127.0.0.1");
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = fixture };
        var suffix = Guid.NewGuid().ToString("N");
        var auth = new { username = "rename_" + suffix[..10], password = Guid.NewGuid().ToString("N") };
        using var signup = await client.PostAsJsonAsync("api/accounts",auth);
        signup.EnsureSuccessStatusCode();
        using var signed = await client.PostAsJsonAsync("api/sessions",auth);
        signed.EnsureSuccessStatusCode();
        var login = await signed.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            login.GetProperty("token").GetString());
        using var created = await client.PostAsJsonAsync("api/local-dev/v1/profile",
            new { templateId=1, name=suffix[..6] });
        created.EnsureSuccessStatusCode();
        const string Rename = "api/local-dev/v1/profile/name";

        using var changed = await client.PutAsJsonAsync(Rename,new { name=suffix[6..12], revision=1, goldCost=0 });
        changed.EnsureSuccessStatusCode();
        var profile = await changed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(suffix[6..12],profile.GetProperty("uname").GetString());
        Assert.Equal(1,profile.GetProperty("rename_count").GetInt32());
        Assert.Equal(2,profile.GetProperty("revision").GetInt64());

        using var replayed = await client.PutAsJsonAsync(Rename,new { name=suffix[6..12], revision=1 });
        replayed.EnsureSuccessStatusCode();
        var replay = await replayed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1,replay.GetProperty("rename_count").GetInt32());

        using var insufficient = await client.PutAsJsonAsync(Rename,new { name=suffix[12..18], revision=2, goldCost=0 });
        Assert.Equal(HttpStatusCode.Conflict,insufficient.StatusCode);
        var problem = await insufficient.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("insufficient_gold",problem.GetProperty("error").GetString());
        var loaded = await client.GetFromJsonAsync<JsonElement>("api/local-dev/v1/profile");
        Assert.Equal(suffix[6..12],loaded.GetProperty("uname").GetString());
        Assert.Equal(2,loaded.GetProperty("revision").GetInt64());
    }
}
