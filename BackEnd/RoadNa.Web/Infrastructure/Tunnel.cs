using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Behind a tunnel (cloudflared) every request comes from this computer over http. The tunnel writes the visitor's own address and "https" in two headers.
/// They are believed only when the connection comes from this computer: anybody else who sends them is ignored.
/// </summary>
public static class Tunnel
{
    public static IServiceCollection AddTunnel(this IServiceCollection services) => services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;   // never the host: links use PUBLIC_URL
        options.ForwardLimit = 1;     // only the last address, the one the tunnel added itself. A visitor can write the ones before it.
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        options.KnownIPNetworks.Add(new(IPAddress.Parse("127.0.0.0"), 8));
        options.KnownProxies.Add(IPAddress.IPv6Loopback);
    });
}
