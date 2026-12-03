using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;
using AccountsLens.Application.Tests.Support;

namespace AccountsLens.Application.Tests;

public class ReverseProxyTests
{
    [Theory]
    [InlineData("KnownProxies", "192.0.2.10")]
    [InlineData("KnownNetworks", "192.0.2.0/24")]
    [InlineData("KnownNetworks", "2001:db8::/64")]
    public async Task TrustedProxyGivesEachForwardedClientItsOwnLoginQuota(string trustKind, string trusted)
    {
        await using var app = await AuthTestHost.CreateAsync(Settings(trustKind, trusted), seedUser: false);
        var proxy = trustKind == "KnownNetworks" && trusted.Contains(':') ? "2001:db8::10" : "192.0.2.10";

        var first = await SendLoginAsync(app, proxy, "198.51.100.1");
        var rejected = await SendLoginAsync(app, proxy, "198.51.100.1");
        var otherClient = await SendLoginAsync(app, proxy, "198.51.100.2");

        Assert.Equal(401, first);
        Assert.Equal(429, rejected);
        Assert.Equal(401, otherClient);
    }

    [Theory]
    [InlineData(false, "192.0.2.10")]
    [InlineData(true, "203.0.113.10")]
    public async Task DisabledOrUnknownProxyCannotEvadeQuotaWithSpoofedClientIp(bool enabled, string remoteIp)
    {
        var settings = Settings();
        settings["ReverseProxy:Enabled"] = enabled.ToString();
        await using var app = await AuthTestHost.CreateAsync(settings, seedUser: false);

        var first = await SendLoginAsync(app, remoteIp, "198.51.100.1");
        var rejected = await SendLoginAsync(app, remoteIp, "198.51.100.2");

        Assert.Equal(401, first);
        Assert.Equal(429, rejected);
    }

    [Fact]
    public async Task DefaultHopLimitIgnoresSpoofedLeftmostAddress()
    {
        await using var app = await AuthTestHost.CreateAsync(Settings(), seedUser: false);

        var first = await SendLoginAsync(app, "192.0.2.10", "203.0.113.1, 198.51.100.1");
        var rejected = await SendLoginAsync(app, "192.0.2.10", "203.0.113.2, 198.51.100.1");
        var otherClient = await SendLoginAsync(app, "192.0.2.10", "203.0.113.1, 198.51.100.2");

        Assert.Equal(401, first);
        Assert.Equal(429, rejected);
        Assert.Equal(401, otherClient);
    }

    [Theory]
    [InlineData("KnownNetworks", "192.0.2.0/24", 401)]
    [InlineData("KnownProxies", "192.0.2.10", 429)]
    public async Task MultipleHopsStopAtFirstUnknownIntermediateProxy(string trustKind, string trusted,
        int secondStatus)
    {
        var settings = Settings(trustKind, trusted);
        settings["ReverseProxy:ForwardLimit"] = "2";
        await using var app = await AuthTestHost.CreateAsync(settings, seedUser: false);

        var first = await SendLoginAsync(app, "192.0.2.10", "198.51.100.1, 192.0.2.20");
        var second = await SendLoginAsync(app, "192.0.2.10", "198.51.100.2, 192.0.2.20");

        Assert.Equal(401, first);
        Assert.Equal(secondStatus, second);
    }

    [Theory]
    [InlineData(true, "192.0.2.10", "https", "198.51.100.1")]
    [InlineData(true, "::ffff:192.0.2.10", "https", "198.51.100.1")]
    [InlineData(true, "203.0.113.10", "http", "203.0.113.10")]
    [InlineData(false, "192.0.2.10", "http", "192.0.2.10")]
    [InlineData(true, "127.0.0.1", "http", "127.0.0.1")]
    [InlineData(true, null, "http", null)]
    public async Task OnlyTrustedProxyCanForwardSchemeAndHostIsPreserved(
        bool enabled, string? remoteIp, string scheme, string? clientIp)
    {
        var settings = Settings();
        settings["ReverseProxy:Enabled"] = enabled.ToString();
        await using var app = await AuthTestHost.CreateAsync(settings, seedUser: false,
            configureEndpoints: application => application.MapGet("/api/v1/proxy-probe", (HttpContext context) =>
                Results.Json(new
                {
                    scheme = context.Request.Scheme,
                    host = context.Request.Host.Value,
                    clientIp = context.Connection.RemoteIpAddress?.ToString()
                })));

        var result = await app.GetTestServer().SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = remoteIp is null ? null : IPAddress.Parse(remoteIp);
            context.Request.Path = "/api/v1/proxy-probe";
            context.Request.Scheme = "http";
            context.Request.Host = new HostString("api.example");
            context.Request.Headers["X-Forwarded-For"] = "198.51.100.1";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
            context.Request.Headers["X-Forwarded-Host"] = "attacker.example";
        });

        using var body = await JsonDocument.ParseAsync(result.Response.Body);
        Assert.Equal(scheme, body.RootElement.GetProperty("scheme").GetString());
        Assert.Equal("api.example", body.RootElement.GetProperty("host").GetString());
        Assert.Equal(clientIp, body.RootElement.TryGetProperty("clientIp", out var address)
            ? address.GetString() : null);
    }

    [Theory]
    [InlineData("ReverseProxy:KnownProxies:0", "invalid")]
    [InlineData("ReverseProxy:KnownProxies:0", "0.0.0.0")]
    [InlineData("ReverseProxy:KnownNetworks:0", "192.0.2.0/99")]
    [InlineData("ReverseProxy:KnownNetworks:0", "0.0.0.0/0")]
    [InlineData("ReverseProxy:ForwardLimit", "0")]
    [InlineData("ReverseProxy:ForwardLimit", "11")]
    public async Task InvalidTrustConfigurationPreventsStartup(string key, string value)
    {
        var settings = Settings();
        settings[key] = value;
        await Assert.ThrowsAsync<OptionsValidationException>(async () =>
        {
            await using var app = await AuthTestHost.CreateAsync(settings, seedUser: false);
        });
    }

    [Fact]
    public async Task EnablingForwardingWithoutExplicitTrustPreventsStartup()
    {
        await Assert.ThrowsAsync<OptionsValidationException>(async () =>
        {
            await using var app = await AuthTestHost.CreateAsync(
                new Dictionary<string, string?> { ["ReverseProxy:Enabled"] = "true" }, seedUser: false);
        });
    }

    private static Dictionary<string, string?> Settings(string trustKind = "KnownProxies", string trusted = "192.0.2.10") => new()
    {
        ["ReverseProxy:Enabled"] = "true",
        [$"ReverseProxy:{trustKind}:0"] = trusted,
        ["RateLimit:LoginPermitLimit"] = "1"
    };

    private static async Task<int> SendLoginAsync(WebApplication app, string remoteIp, string forwardedFor)
    {
        using var client = new HttpClient(app.GetTestServer().CreateHandler(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);
        })) { BaseAddress = new Uri("http://api.example") };
        client.DefaultRequestHeaders.Add("Origin", AuthTestHost.TrustedOrigin);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { email = "admin@example.com", password = "wrong-password" });
        return (int)response.StatusCode;
    }
}
