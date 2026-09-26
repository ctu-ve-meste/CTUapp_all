using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace CtuApp.Backend.Services;

// Centralizovaná SSRF ochrana pro odchozí požadavky na URL pocházející z externích zdrojů
// (URL obálek z DB feedů, Google Books thumbnaily). Validace IP adresy probíhá přímo v okamžiku
// TCP připojení (ConnectCallback), ne jen jednou předem na úrovni DNS resolve - tím se eliminuje
// TOCTOU okno pro DNS rebinding, protože socket se vždy připojuje na adresu ověřenou těsně předtím.
public static class SsrfProtection
{
    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();

            if (bytes[0] == 0) return false;                                   // "this network"
            if (bytes[0] == 10) return false;                                  // 10.0.0.0/8
            if (bytes[0] == 127) return false;                                 // loopback
            if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) return false; // 100.64.0.0/10 (CGNAT)
            if (bytes[0] == 169 && bytes[1] == 254) return false;              // link-local + cloud metadata 169.254.169.254
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return false; // 172.16.0.0/12
            if (bytes[0] == 192 && bytes[1] == 168) return false;              // 192.168.0.0/16
            if (bytes[0] >= 224) return false;                                 // multicast/reserved (224.0.0.0+)

            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (IPAddress.IsLoopback(address)) return false;
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast) return false;

            var bytes = address.GetAddressBytes();
            if ((bytes[0] & 0xFE) == 0xFC) return false; // fc00::/7 unique local address

            return true;
        }

        return false;
    }

    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);
        var safeAddress = Array.Find(addresses, IsPublicAddress)
            ?? throw new HttpRequestException($"SSRF ochrana: cíl '{context.DnsEndPoint.Host}' nesměřuje na povolenou veřejnou adresu.");

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(new IPEndPoint(safeAddress, context.DnsEndPoint.Port), cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
