using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.HttpOverrides;

namespace CtuApp.Backend.Services;

/// <summary>
/// Komu věříme hlavičku X-Forwarded-For. Dřív se věřilo komukoli (seznamy proxy byly vyprázdněné), a protože
/// port 5000 poslouchá i zvenku, mohl kdokoli poslat vlastní X-Forwarded-For a tvářit se jako jiná IP.
/// Tím se obešly všechny limity po IP (např. 5 pokusů na admin heslo za 15 minut).
/// Teď se hlavičce věří jen od zdrojů z privátních a loopback sítí (reverzní proxy na stejném serveru
/// nebo v Dockeru vidí backend jako adresu docker bridge, např. 172.18.0.1). Spojení přímo z internetu
/// má veřejnou IP, takže se jeho X-Forwarded-For ignoruje a limity se počítají podle skutečné adresy.
/// Další sítě lze přidat v <c>ForwardedHeaders__TrustedNetworks</c> (CIDR nebo IP, oddělené čárkou),
/// např. když proxy běží na jiném stroji s veřejnou adresou.
/// </summary>
public static class TrustedProxies
{
    public const string ConfigKey = "ForwardedHeaders:TrustedNetworks";

    private static readonly string[] DefaultNetworks =
    [
        "127.0.0.0/8", "::1/128",
        "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16",
        "fc00::/7", "fe80::/10",
    ];

    public static void Configure(ForwardedHeadersOptions options, IConfiguration config)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        var extra = (config[ConfigKey] ?? string.Empty)
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var entry in DefaultNetworks.Concat(extra))
            options.KnownIPNetworks.Add(ParseNetwork(entry));
    }

    internal static System.Net.IPNetwork ParseNetwork(string text)
    {
        if (System.Net.IPNetwork.TryParse(text, out var network)) return network;
        if (IPAddress.TryParse(text, out var address))
            return new System.Net.IPNetwork(address, address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128);
        throw new InvalidOperationException($"{ConfigKey}: '{text}' není platná IP adresa ani CIDR (např. 203.0.113.0/24).");
    }
}
