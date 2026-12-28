using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Tests.Services;

/// <summary>Behind a tunnel: each visitor has their own limits and https is known. Headers from another computer count for nothing.</summary>
public class TunnelTests
{
    private readonly RequestDelegate site;
    private readonly IServiceProvider services;

    public TunnelTests()
    {
        services = new ServiceCollection().AddLogging().AddTunnel().AddAskLimits().BuildServiceProvider();
        // The same order as in Program.cs: the headers first, then the limits.
        var app = new ApplicationBuilder(services);
        app.UseForwardedHeaders();
        app.UseRateLimiter();
        app.Run(http => http.Response.WriteAsync("ok"));
        site = app.Build();
    }

    private async Task<HttpContext> AskAsync(string connection, string? visitor, string? proto = "https")
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Connection.RemoteIpAddress = IPAddress.Parse(connection);
        http.Request.Scheme = "http";
        http.Request.Host = new HostString("localhost", 5180);
        if (visitor is not null) http.Request.Headers["X-Forwarded-For"] = visitor;
        if (proto is not null) http.Request.Headers["X-Forwarded-Proto"] = proto;
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new EnableRateLimitingAttribute(AskLimits.FindCity)), "find city"));
        await site(http);
        return http;
    }

    private async Task UseUpAsync(string connection, string? visitor)
    {
        for (var i = 0; i < AskLimits.FindCityPerMinute; i++)
            Assert.Equal(200, (await AskAsync(connection, visitor)).Response.StatusCode);
        Assert.Equal(429, (await AskAsync(connection, visitor)).Response.StatusCode);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    public async Task Two_visitors_behind_the_tunnel_have_their_own_limits(string tunnel)
    {
        await UseUpAsync(tunnel, "203.0.113.7");
        Assert.Equal(200, (await AskAsync(tunnel, "203.0.113.8")).Response.StatusCode);
        Assert.Equal(200, (await AskAsync(tunnel, "2001:db8::8")).Response.StatusCode);
    }

    [Fact]
    public async Task The_tunnel_tells_the_address_and_https()
    {
        var http = await AskAsync("127.0.0.1", "203.0.113.7");
        Assert.Equal(("203.0.113.7", true), (http.Connection.RemoteIpAddress!.ToString(), http.Request.IsHttps));

        var plain = await AskAsync("127.0.0.1", null, null);   // his own browser, without a tunnel
        Assert.Equal(("127.0.0.1", false), (plain.Connection.RemoteIpAddress!.ToString(), plain.Request.IsHttps));
    }

    [Theory]
    [InlineData("192.168.1.50")]
    [InlineData("10.0.0.4")]
    [InlineData("203.0.113.99")]
    [InlineData("2001:db8::99")]
    public async Task Headers_from_another_computer_are_ignored(string other)
    {
        var http = await AskAsync(other, "203.0.113.7");
        Assert.Equal((other, false), (http.Connection.RemoteIpAddress!.ToString(), http.Request.IsHttps));

        // A new invented address each time does not give new tries.
        for (var i = 1; i < AskLimits.FindCityPerMinute; i++) await AskAsync(other, $"198.51.100.{i}");
        Assert.Equal(429, (await AskAsync(other, "198.51.100.200")).Response.StatusCode);
    }

    [Fact]
    public async Task A_visitor_cannot_invent_an_address_in_front_of_the_one_the_tunnel_adds()
    {
        var http = await AskAsync("127.0.0.1", "127.0.0.1, 198.51.100.1, 203.0.113.7");
        Assert.Equal("203.0.113.7", http.Connection.RemoteIpAddress!.ToString());
    }
}
