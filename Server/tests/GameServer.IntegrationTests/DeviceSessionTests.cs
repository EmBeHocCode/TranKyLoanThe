using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.IntegrationTests;

public class DeviceSessionTests
{
    [Fact]
    public async Task ResumeRotatesOnlyOneDevicesAccessAndEitherLogoutRevokesIt()
    {
        Assert.True(Uri.TryCreate(Environment.GetEnvironmentVariable("TRANKY_TEST_URL"),UriKind.Absolute,out var uri)
            && uri.Scheme=="http" && uri.Host=="127.0.0.1");
        using var http=new HttpClient(new HttpClientHandler { UseProxy=false }) { BaseAddress=uri };
        var credentials=new { username="test_"+Guid.NewGuid().ToString("N")[..12],password=Guid.NewGuid().ToString("N") };
        using var registration=await http.PostAsJsonAsync("api/accounts",credentials);
        Assert.Equal(HttpStatusCode.Created,registration.StatusCode);
        const string devicePath="api/sessions/device", resumePath="api/sessions/resume", profile="api/local-dev/v1/profile";
        async Task<(string Access,string Device)> SignIn()
        {
            using var response=await http.PostAsJsonAsync(devicePath,credentials);
            response.EnsureSuccessStatusCode();
            var json=await response.Content.ReadFromJsonAsync<JsonElement>();
            return (json.GetProperty("token").GetString()!,json.GetProperty("deviceToken").GetString()!);
        }
        async Task<string?> Check(HttpMethod method,string path,string token,HttpStatusCode expected)
        {
            using var request=new HttpRequestMessage(method,path);
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            using var response=await http.SendAsync(request);
            Assert.Equal(expected,response.StatusCode);
            if (path!=resumePath || !response.IsSuccessStatusCode) return null;
            var json=await response.Content.ReadFromJsonAsync<JsonElement>();
            return json.GetProperty("token").GetString();
        }
        var first=await SignIn();
        var other=await SignIn();
        await Check(HttpMethod.Get,profile,first.Device,HttpStatusCode.Unauthorized);
        await Check(HttpMethod.Post,resumePath,first.Access,HttpStatusCode.Unauthorized);
        var access=await Check(HttpMethod.Post,resumePath,first.Device,HttpStatusCode.OK);
        await Check(HttpMethod.Get,profile,first.Access,HttpStatusCode.Unauthorized);
        await Check(HttpMethod.Get,profile,access!,HttpStatusCode.OK);
        await Check(HttpMethod.Delete,devicePath,first.Device,HttpStatusCode.NoContent);
        await Check(HttpMethod.Get,profile,access!,HttpStatusCode.Unauthorized);
        await Check(HttpMethod.Post,resumePath,first.Device,HttpStatusCode.Unauthorized);
        await Check(HttpMethod.Get,profile,other.Access,HttpStatusCode.OK);
        await Check(HttpMethod.Delete,"api/sessions/current",other.Access,HttpStatusCode.NoContent);
        await Check(HttpMethod.Post,resumePath,other.Device,HttpStatusCode.Unauthorized);
    }
}
