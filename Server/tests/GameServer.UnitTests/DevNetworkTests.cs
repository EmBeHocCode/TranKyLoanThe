using System.Net;
using TranKyLoanThe.GameServer.Host;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.UnitTests;

public class DevNetworkTests
{
    [Theory]
    [InlineData("http://127.0.0.1:5104",false,true)]
    [InlineData("https://192.168.1.4:5105",true,true)]
    [InlineData("https://172.31.0.15:5105",true,true)]
    [InlineData("https://192.168.1.4:5105",false,false)]
    [InlineData("http://192.168.1.4:5105",true,false)]
    [InlineData("https://0.0.0.0:5105",true,false)]
    [InlineData("https://203.0.113.1:5105",true,false)]
    public void LocalDevBindingsUseExplicitMode(string url, bool allowLan, bool allowed) =>
        Assert.Equal(allowed, DevNetwork.IsValidBinding(new Uri(url),allowLan));

    [Fact]
    public void LanLimitsPeersAndPrototypePaths()
    {
        Assert.True(DevNetwork.IsAllowedPeer(IPAddress.Parse("192.168.1.8"),true,true));
        Assert.False(DevNetwork.IsAllowedPeer(IPAddress.Parse("192.168.1.8"),true,false));
        Assert.False(DevNetwork.IsAllowedPeer(IPAddress.Parse("203.0.113.1"),true,true));
        Assert.True(DevNetwork.IsAllowedRoute("/api/local-dev/v1/config/unlocks/106"));
        Assert.False(DevNetwork.IsAllowedRoute("/api/local-dev/v1/config/unlocks/106/cart"));
        Assert.True(DevNetwork.IsAllowedRoute("/api/local-dev/v1/profile/fashion"));
        Assert.False(DevNetwork.IsAllowedRoute("/api/local-dev/v1/profile/fashion/grant"));
        const string route="/api/local-dev/v1/campaign/replays/";
        var battle=Guid.NewGuid();
        Assert.True(DevNetwork.IsAllowedRoute(route+battle));
        Assert.False(DevNetwork.IsAllowedRoute(route+Guid.Empty));
        Assert.False(DevNetwork.IsAllowedRoute(route+battle+"/events"));
        Assert.False(DevNetwork.IsAllowedRoute(route+battle.ToString("N")));
        const string deployment="/api/local-dev/v1/campaign/deployment/";
        Assert.True(DevNetwork.IsAllowedRoute(deployment+"100206"));
        foreach (var suffix in new[] { "", "0", "-1", "abc", "100206/claim", "2147483648" })
            Assert.False(DevNetwork.IsAllowedRoute(deployment+suffix));
        Assert.False(DevNetwork.IsAllowedRoute("/api/rooms"));
    }
}
