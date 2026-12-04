using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Application.Services;
using AccountsLens.Application.Tests.Support;
using AccountsLens.Contracts.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AccountsLens.Application.Tests;

/// <summary>
/// 认证授权 HTTP 端到端测试：TestServer + EF InMemory + 内存会话存储。
/// 对应 specs/backend/api-design.md「认证与会话」「统一响应」、specs/backend/logging-security.md「审计与安全事件受控值」 与 specs/frontend/auth.md「浏览器 Cookie Session」。
/// </summary>
public class AuthFlowTests
{
    private const string Email = AuthTestHost.Email;
    private const string Password = AuthTestHost.Password;
    private const string CookieName = AuthTestHost.CookieName;
    private const string TrustedOrigin = AuthTestHost.TrustedOrigin;

    [Fact]
    public async Task LoginSucceedsWithSecureCookieAndEnvelope()
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        var setCookie = ExtractSessionSetCookie(response);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);

        using var envelope = await ReadEnvelopeAsync(response);
        Assert.True(envelope.RootElement.GetProperty("succeed").GetBoolean());
        Assert.Equal(Email, envelope.RootElement.GetProperty("data").GetProperty("email").GetString());
        Assert.Equal("platformAdmin",
            envelope.RootElement.GetProperty("data").GetProperty("role").GetString());
        Assert.False(string.IsNullOrWhiteSpace(envelope.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task SessionIdNeverAppearsInLoginResponseBody()
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client);
        var sessionId = ExtractSessionCookieValue(response);
        var body = await response.Content.ReadAsStringAsync();

        Assert.False(string.IsNullOrWhiteSpace(sessionId));
        Assert.DoesNotContain(sessionId, body);
        Assert.DoesNotContain(Password, body);
    }

    [Fact]
    public async Task LoginServiceReturnsNoIdentityAfterPersistingCredentialFailure()
    {
        await using var app = await CreateApplicationAsync();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
            var result = await service.LoginAsync(new LoginRequest(Email, "wrong-password"));
            Assert.Null(result);
        }

        await using var verification = app.Services.CreateAsyncScope();
        var events = verification.ServiceProvider.GetRequiredService<IRepository<SecurityEventEntity, Guid>>();
        var entry = Assert.Single(await events.ListAsync());
        Assert.Equal("LOGIN_FAILED", entry.EventType);
        Assert.Equal("DENIED", entry.Result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidCredentialsReturnSame401AndWriteSecurityEvent(bool seedUser)
    {
        await using var app = await CreateApplicationAsync(seedUser: seedUser);
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client, password: "wrong-password");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        using var envelope = await ReadEnvelopeAsync(response);
        Assert.False(envelope.RootElement.GetProperty("succeed").GetBoolean());
        Assert.Equal("INVALID_CREDENTIALS", envelope.RootElement.GetProperty("code").GetString());
        Assert.Equal("邮箱或密码错误", envelope.RootElement.GetProperty("message").GetString());
        Assert.False(string.IsNullOrWhiteSpace(envelope.RootElement.GetProperty("traceId").GetString()));

        await using var scope = app.Services.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IRepository<SecurityEventEntity, Guid>>();
        var entries = await events.ListAsync();
        var entry = Assert.Single(entries);
        Assert.Equal("LOGIN_FAILED", entry.EventType);
        Assert.Equal("DENIED", entry.Result);
        Assert.Equal("Unknown", entry.ActorRole);
        Assert.Null(entry.ActorUserId);
    }

    [Fact]
    public async Task LoginExceedingConfiguredRateLimitReturns429EnvelopeAndRetryAfter()
    {
        await using var app = await CreateApplicationAsync(
            settings: new Dictionary<string, string?>
            {
                ["RateLimit:LoginPermitLimit"] = "2",
                ["RateLimit:LoginWindowSeconds"] = "60"
            }, seedUser: true);
        using var client = app.GetTestClient();

        using var first = await LoginAsync(client, password: "wrong-password");
        using var second = await LoginAsync(client, password: "wrong-password");
        using var rejected = await LoginAsync(client, password: "wrong-password");

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("60", rejected.Headers.RetryAfter?.ToString());
        using var envelope = await ReadEnvelopeAsync(rejected);
        Assert.False(envelope.RootElement.GetProperty("succeed").GetBoolean());
        Assert.Equal("RATE_LIMIT_EXCEEDED", envelope.RootElement.GetProperty("code").GetString());

        using var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task LoginSucceedsWritesSecurityEventWithActor()
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var scope = app.Services.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IRepository<SecurityEventEntity, Guid>>();
        var entries = await events.ListAsync();
        var entry = Assert.Single(entries);
        Assert.Equal("LOGIN_SUCCEEDED", entry.EventType);
        Assert.Equal("SUCCESS", entry.Result);
        Assert.Equal("PlatformAdmin", entry.ActorRole);
        Assert.NotNull(entry.ActorUserId);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public async Task LoginWithMalformedInputReturns400(string email)
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client, email: email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var envelope = await ReadEnvelopeAsync(response);
        Assert.Equal("INVALID_REQUEST", envelope.RootElement.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://evil.example")]
    public async Task StateChangingRequestsWithMissingOrUntrustedOriginReturn403(string? origin)
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client, origin: origin);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var envelope = await ReadEnvelopeAsync(response);
        Assert.Equal("INVALID_ORIGIN", envelope.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ConfiguredTrustedOriginIsAccepted()
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client, origin: TrustedOrigin);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MeWithoutSessionReturns401()
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/api/v1/auth/me");

        // GET 是安全方法，不经 Origin 校验；无会话直接 401。
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var envelope = await ReadEnvelopeAsync(response);
        Assert.Equal("AUTHENTICATION_REQUIRED", envelope.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task MeWithSessionRestoresIdentity()
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();
        using var loginResponse = await LoginAsync(client);
        var cookie = ExtractSessionCookieHeader(loginResponse);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Add("Cookie", cookie);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var envelope = await ReadEnvelopeAsync(response);
        var data = envelope.RootElement.GetProperty("data");
        Assert.Equal(Email, data.GetProperty("email").GetString());
        Assert.Equal("platformAdmin", data.GetProperty("role").GetString());
    }

    [Fact]
    public async Task LogoutRevokesSessionAndClearsCookie()
    {
        await using var app = await CreateApplicationAsync(seedUser: true);
        using var client = app.GetTestClient();
        using var loginResponse = await LoginAsync(client);
        var cookie = ExtractSessionCookieHeader(loginResponse);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logoutRequest.Headers.Add("Origin", "http://localhost");
        logoutRequest.Headers.Add("Cookie", cookie);
        using var logoutResponse = await client.SendAsync(logoutRequest);

        Assert.Equal(HttpStatusCode.OK, logoutResponse.StatusCode);
        Assert.Equal("no-store", logoutResponse.Headers.CacheControl?.ToString());
        var cleared = ExtractSessionSetCookie(logoutResponse);
        Assert.Contains("expires=", cleared, StringComparison.OrdinalIgnoreCase);

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        meRequest.Headers.Add("Cookie", cookie);
        using var meResponse = await client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, meResponse.StatusCode);

        await using var scope = app.Services.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IRepository<SecurityEventEntity, Guid>>();
        var entries = await events.ListAsync();
        Assert.Contains(entries, e => e.EventType == "LOGOUT" && e.Result == "SUCCESS");
    }

    private static Task<WebApplication> CreateApplicationAsync(
        IDictionary<string, string?>? settings = null, bool seedUser = true)
    {
        return AuthTestHost.CreateAsync(settings, seedUser);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client,
        string email = Email, string password = Password, string? origin = "http://localhost")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login");
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        request.Content = JsonContent.Create(new { email, password });
        return await client.SendAsync(request);
    }

    private static string ExtractSessionSetCookie(HttpResponseMessage response)
    {
        return response.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith($"{CookieName}=", StringComparison.Ordinal));
    }

    private static string ExtractSessionCookieValue(HttpResponseMessage response)
    {
        var setCookie = ExtractSessionSetCookie(response);
        return setCookie[$"{CookieName}=".Length..].Split(';')[0];
    }

    private static string ExtractSessionCookieHeader(HttpResponseMessage response)
    {
        return $"{CookieName}={ExtractSessionCookieValue(response)}";
    }

    private static async Task<JsonDocument> ReadEnvelopeAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body);
    }
}
