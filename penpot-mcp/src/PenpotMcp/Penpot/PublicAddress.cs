using System.Net;
using System.Net.Sockets;

namespace PenpotMcp.Penpot;

/// <summary>
/// The addresses the MCP agrees to download an image from: public ones. A loopback, private (RFC 1918,
/// fc00::/7), link-local or unspecified address would let an image url reach the machine's own services.
/// </summary>
public static class PublicAddress
{
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)) return false;
        var b = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetwork
            ? !(b[0] is 0 or 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254))
            : !((b[0] & 0xFE) == 0xFC || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal);
    }

    /// <summary>A client that resolves the host itself, refuses a non-public address, and connects to the address it checked (a redirect or a rebinding cannot get round it).</summary>
    public static SocketsHttpHandler Handler() => new()
    {
        ConnectCallback = async (context, ct) =>
        {
            var host = context.DnsEndPoint.Host;
            IPAddress[] addresses;
            try { addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(host, ct); }
            catch (ArgumentException)
            {
                throw new UnsafeAddressException($"{host} resolves to an unspecified address: only public addresses are downloaded");
            }
            var refused = addresses.FirstOrDefault(a => !IsPublic(a));
            if (refused is not null)
                throw new UnsafeAddressException($"{host} resolves to {refused}, a loopback, private, link-local or unspecified address: only public addresses are downloaded");
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        },
    };
}

public sealed class UnsafeAddressException(string message) : InvalidOperationException(message);
