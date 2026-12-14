using System.Net;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CtuApp.Backend.Tests;

/// <summary>X-Forwarded-For smí měnit IP klienta jen od důvěryhodné proxy (jinak jde obejít limit pokusů na admin heslo).</summary>
public class TrustedProxiesTests
{
    private static async Task<IPAddress?> RemoteIpAfterMiddleware(string remote, string? forwardedFor, string? extraNetworks = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [TrustedProxies.ConfigKey] = extraNetworks })
            .Build();
        var options = new ForwardedHeadersOptions();
        TrustedProxies.Configure(options, config);

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        if (forwardedFor is not null) context.Request.Headers["X-Forwarded-For"] = forwardedFor;

        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, Options.Create(options));
        await middleware.Invoke(context);
        return context.Connection.RemoteIpAddress;
    }

    [Fact]
    public async Task Prima_spojeni_z_internetu_nemohou_podvrhnout_IP()
    {
        var ip = await RemoteIpAfterMiddleware("198.51.100.7", "1.2.3.4");
        Assert.Equal(IPAddress.Parse("198.51.100.7"), ip);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("172.18.0.1")]   // docker bridge brána
    [InlineData("::ffff:172.18.0.1")]
    [InlineData("10.0.0.5")]
    [InlineData("192.168.1.10")]
    [InlineData("::1")]
    public async Task Proxy_z_privatni_site_urcuje_IP_klienta(string proxy)
    {
        var ip = await RemoteIpAfterMiddleware(proxy, "203.0.113.9");
        Assert.Equal(IPAddress.Parse("203.0.113.9"), ip);
    }

    [Fact]
    public async Task Podvrzena_hlavicka_za_proxy_se_nevyuzije()
    {
        // Klient poslal X-Forwarded-For: 1.2.3.4, proxy připojila skutečnou IP 203.0.113.9 – platí poslední záznam.
        var ip = await RemoteIpAfterMiddleware("172.18.0.1", "1.2.3.4, 203.0.113.9");
        Assert.Equal(IPAddress.Parse("203.0.113.9"), ip);
    }

    [Fact]
    public async Task Dalsi_dulezityci_sit_jde_pridat_v_konfiguraci()
    {
        var ip = await RemoteIpAfterMiddleware("198.51.100.7", "203.0.113.9", "198.51.100.0/24");
        Assert.Equal(IPAddress.Parse("203.0.113.9"), ip);
        var single = await RemoteIpAfterMiddleware("198.51.100.7", "203.0.113.9", "198.51.100.7");
        Assert.Equal(IPAddress.Parse("203.0.113.9"), single);
    }

    [Fact]
    public void Neplatna_sit_v_konfiguraci_shodi_start()
    {
        Assert.Throws<InvalidOperationException>(() => TrustedProxies.ParseNetwork("neni-ip"));
    }
}
