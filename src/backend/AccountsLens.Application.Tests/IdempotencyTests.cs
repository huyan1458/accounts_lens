using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AccountsLens.Application.Idempotency;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Application.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AccountsLens.Application.Tests;

/// <summary>
/// Idempotency-Key 幂等边界测试（specs/backend/architecture.md「HTTP 幂等请求边界」）：
/// 相同键相同请求重放原结果（含 Set-Cookie/Cache-Control）、不重复执行业务与成功事件；
/// 相同键不同指纹 409 IDEMPOTENCY_KEY_REUSED；失败不占键。
/// </summary>
public class IdempotencyTests
{
    private const string LoginPath = "/api/v1/auth/login";

    [Fact]
    public async Task SameKeySameRequestReplaysResponseWithoutReexecuting()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();
        var key = Guid.NewGuid().ToString("N");

        using var first = await LoginAsync(client, key);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var originalCookie = ExtractSetCookie(first);

        // 相同请求：正文 JSON 属性顺序不同、空白不同，规范化后视为同一请求。
        using var replay = await LoginAsync(client, key,
            body: """{ "password": "Passw0rd!",  "email": "admin@example.com" }""");

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal("true", replay.Headers.GetValues(IdempotencyMiddleware.ReplayedHeaderName)
            .Single());
        Assert.Equal(originalCookie, ExtractSetCookie(replay));
        Assert.Equal("no-store", replay.Headers.CacheControl?.ToString());
        Assert.Equal(await first.Content.ReadAsStringAsync(),
            await replay.Content.ReadAsStringAsync());

        // 重放不重复执行业务：安全事件仍只有首次登录一条。
        Assert.Equal(1, await CountSecurityEventsAsync(app));
    }

    [Fact]
    public async Task SameKeyDifferentBodyReturns409Reused()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();
        var key = Guid.NewGuid().ToString("N");
        using var first = await LoginAsync(client, key);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var conflict = await LoginAsync(client, key, password: "AnotherPass1!");

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var envelope = await ReadEnvelopeAsync(conflict);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", envelope.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task QueryParametersAreNormalizedInFingerprint()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();
        var key = Guid.NewGuid().ToString("N");

        using var first = await LoginAsync(client, key, query: "?a=1&b=2");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // 查询参数顺序不同视为同一请求 → 重放。
        using var replay = await LoginAsync(client, key, query: "?b=2&a=1");
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.True(replay.Headers.Contains(IdempotencyMiddleware.ReplayedHeaderName));

        // 查询参数值不同视为不同请求 → 409。
        using var conflict = await LoginAsync(client, key, query: "?a=1&b=3");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var envelope = await ReadEnvelopeAsync(conflict);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", envelope.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task DifferentKeyExecutesAgainWithNewSession()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();

        using var first = await LoginAsync(client, Guid.NewGuid().ToString("N"));
        using var second = await LoginAsync(client, Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(second.Headers.Contains(IdempotencyMiddleware.ReplayedHeaderName));
        Assert.NotEqual(ExtractSetCookie(first), ExtractSetCookie(second));
        Assert.Equal(2, await CountSecurityEventsAsync(app));
    }

    [Fact]
    public async Task FailedRequestDoesNotConsumeKey()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();
        var key = Guid.NewGuid().ToString("N");

        using var failed = await LoginAsync(client, key, password: "wrong-password");
        Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);

        // 失败不占键：修正密码后同一键正常执行，且不是重放。
        using var retry = await LoginAsync(client, key);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.False(retry.Headers.Contains(IdempotencyMiddleware.ReplayedHeaderName));
    }

    [Fact]
    public async Task RequestsWithoutKeyPassThrough()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();

        using var first = await LoginAsync(client, idempotencyKey: null);
        using var second = await LoginAsync(client, idempotencyKey: null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(first.Headers.Contains(IdempotencyMiddleware.ReplayedHeaderName));
        Assert.Equal(2, await CountSecurityEventsAsync(app));
    }

    [Fact]
    public async Task ConcurrentSameKeyWhileInProgressReturns409()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();
        var key = Guid.NewGuid().ToString("N");

        // 预占执行中锁，模拟首个请求仍在执行。
        var cache = app.Services.GetRequiredService<ICacheRepository>();
        var scope = RequestFingerprint.ComputeScope("anonymous", "POST",
            "/api/v{version:apiVersion}/auth/login", key);
        Assert.NotNull(await cache.AcquireLockAsync(scope + ":lock", TimeSpan.FromSeconds(30)));

        using var response = await LoginAsync(client, key);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var envelope = await ReadEnvelopeAsync(response);
        Assert.Equal("IDEMPOTENCY_KEY_IN_PROGRESS",
            envelope.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task OverlongKeyReturns400()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();

        using var response = await LoginAsync(client, new string('k', 201));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var envelope = await ReadEnvelopeAsync(response);
        Assert.Equal("INVALID_REQUEST", envelope.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SafeMethodsIgnoreIdempotencyKey()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Add(IdempotencyMiddleware.HeaderName, Guid.NewGuid().ToString("N"));
        using var response = await client.SendAsync(request);

        // GET 直接进入认证边界返回 401，幂等中间件不产生任何记录。
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client,
        string? idempotencyKey, string email = AuthTestHost.Email,
        string password = AuthTestHost.Password, string? query = null, string? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, LoginPath + query);
        request.Headers.Add("Origin", "http://localhost");
        if (idempotencyKey is not null)
        {
            request.Headers.Add(IdempotencyMiddleware.HeaderName, idempotencyKey);
        }

        request.Content = body is not null
            ? new StringContent(body, Encoding.UTF8, "application/json")
            : JsonContent.Create(new { email, password });
        return await client.SendAsync(request);
    }

    private static string ExtractSetCookie(HttpResponseMessage response)
    {
        return response.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith($"{AuthTestHost.CookieName}=", StringComparison.Ordinal));
    }

    private static async Task<int> CountSecurityEventsAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IRepository<SecurityEventEntity, Guid>>();
        return await events.CountAsync(e => e.EventType == "LOGIN_SUCCEEDED");
    }

    private static async Task<JsonDocument> ReadEnvelopeAsync(HttpResponseMessage response)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}
