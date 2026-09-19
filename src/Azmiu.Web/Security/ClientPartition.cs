using System.Net;
using System.Net.Sockets;

namespace Azmiu.Web.Security;

/// <summary>
/// Rate limit üçün ziyarətçinin açarı. IPv4 ünvanı olduğu kimi, IPv6 isə /64 prefiksi ilə götürülür: bir abunəçiyə
/// adətən bütöv /64 verilir və ondan milyonlarla ünvan yaratmaq pulsuzdur — hər ünvana ayrıca limit vermək olmaz.
/// </summary>
public static class ClientPartition
{
    public static string Key(HttpContext context) => Key(context.Connection.RemoteIpAddress);

    public static string Key(IPAddress? address)
    {
        if (address is null)
            return "unknown";

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address.ToString();

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }
}
