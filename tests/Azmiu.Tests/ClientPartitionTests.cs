extern alias webapp;

using System.Net;
using webapp::Azmiu.Web.Security;

namespace Azmiu.Tests;

/// <summary>Rate limit açarı: IPv6-da bir abunəçinin /64-ü bir ziyarətçidir — ünvanı dəyişməklə limitdən qaçmaq olmur.</summary>
public class ClientPartitionTests
{
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2::9", "2001:db8:1:2::/64")]
    public void Key_GroupsIpv6ByPrefix(string address, string expected) =>
        Assert.Equal(expected, ClientPartition.Key(IPAddress.Parse(address)));

    [Fact]
    public void Key_WithoutAddress_IsShared() => Assert.Equal("unknown", ClientPartition.Key((IPAddress?)null));
}
