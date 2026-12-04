using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using OptionFactory = Microsoft.Extensions.Options.Options;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Idempotency;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Application.Tests.Support;
using StackExchange.Redis;

namespace AccountsLens.Application.Tests;

public sealed class RedisFactAttribute : FactAttribute
{
    public RedisFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ACCOUNTS_LENS_TEST_REDIS")))
        {
            Skip = "Set ACCOUNTS_LENS_TEST_REDIS to an isolated Redis server.";
        }
    }
}

public class IdempotencyConcurrencyTests
{
    private static DefaultHttpContext Request(string query = "")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/orders";
        context.Request.QueryString = new QueryString(query);
        context.Request.Headers[IdempotencyMiddleware.HeaderName] = "order";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static Task Run(DefaultHttpContext context, ICacheRepository cache, RequestDelegate handler) =>
        new IdempotencyMiddleware(handler).InvokeAsync(context, cache,
            new HttpContextCurrentUser(new HttpContextAccessor()),
            OptionFactory.Create(new IdempotencyOptions { InProgressLockSeconds = 5, MaxStoredResponseBytes = 1024 }),
            NullLogger<IdempotencyMiddleware>.Instance);

    private static RedisCacheRepository Cache(IConnectionMultiplexer connection) =>
        new(connection, OptionFactory.Create(new RedisOptions { KeyPrefix = $"test:{Guid.NewGuid():N}:" }));

    private static Task<ConnectionMultiplexer> ConnectAsync() =>
        ConnectionMultiplexer.ConnectAsync(Environment.GetEnvironmentVariable("ACCOUNTS_LENS_TEST_REDIS")!);

    [Theory]
    [InlineData("?a=1&b=2", "?b=2&a=1", true)]
    [InlineData("?a=1%26b%3D2", "?a=1&b=2", false)]
    [InlineData("?a%3Db=c", "?a=b%3Dc", false)]
    [InlineData("?a=1&a=2", "?a=2&a=1", false)]
    [InlineData("?a=1&b=3&a=2", "?a=1&a=2&b=3", true)]
    public async Task FingerprintPreservesQueryBoundariesAndRepeatedValueOrder(string left, string right, bool equal)
    {
        var first = await RequestFingerprint.ComputeAsync(Request(left).Request);
        var second = await RequestFingerprint.ComputeAsync(Request(right).Request);
        Assert.Equal(equal, first == second);
    }

    [RedisFact]
    public async Task ConcurrentRequestsExecuteOnceRenewAndReplay()
    {
        using var connection = await ConnectAsync();
        var cache = Cache(connection);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        async Task Handle(HttpContext context)
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                entered.SetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(20));
            }
            await context.Response.WriteAsync("saved");
        }

        var first = Run(Request(), cache, Handle);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(TimeSpan.FromSeconds(6));
            var others = Enumerable.Range(0, 8).Select(_ => Request()).ToArray();
            await Task.WhenAll(others.Select(other => Run(other, cache, Handle)));
            Assert.All(others, other => Assert.Equal(409, other.Response.StatusCode));
        }
        finally
        {
            release.TrySetResult();
            await first;
        }

        var replay = Request();
        await Run(replay, cache, Handle);
        Assert.True(replay.Response.Headers.ContainsKey(IdempotencyMiddleware.ReplayedHeaderName));
        Assert.Equal(1, calls);
    }

    [RedisFact]
    public async Task ExpiredOwnerCannotRenewCompleteOrDeleteSuccessorAndResultsExpire()
    {
        using var connection = await ConnectAsync();
        var cache = Cache(connection);
        var old = new IdempotencyRecord { Fingerprint = "same", Owner = Guid.NewGuid() };
        var next = old with { Owner = Guid.NewGuid() };
        var result = old with { Owner = null, Completed = true };
        var brief = TimeSpan.FromMilliseconds(100);
        var ttl = TimeSpan.FromSeconds(10);
        Assert.True(await cache.TryAddAsync("key", old, brief));
        await Task.Delay(250);
        Assert.True(await cache.TryAddAsync("key", next, ttl));
        Assert.False(await cache.CompareExchangeAsync("key", old, old, ttl));
        Assert.False(await cache.CompareExchangeAsync("key", old, result, ttl));
        Assert.False(await cache.CompareExchangeAsync("key", old, null, ttl));
        Assert.True(await cache.CompareExchangeAsync("key", next, result, brief));
        Assert.False(await cache.TryAddAsync("key", old, ttl));
        await Task.Delay(250);
        Assert.True(await cache.TryAddAsync("key", old, brief));
    }

    [RedisFact]
    public async Task OversizedResponseIsDeliveredAndDoesNotReserveTheKey()
    {
        using var connection = await ConnectAsync();
        var cache = Cache(connection);
        for (var size = 1025; size <= 1026; size++)
        {
            var request = Request();
            await Run(request, cache, c => c.Response.WriteAsync(new string('x', size)));
            Assert.Equal(size, request.Response.Body.Length);
            Assert.False(request.Response.Headers.ContainsKey(IdempotencyMiddleware.ReplayedHeaderName));
        }
    }

    [Fact]
    public async Task ReservationFailureDoesNotRunBusinessCode()
    {
        var cache = new InMemoryCacheRepository { FailReservation = true };
        var calls = 0;
        await Assert.ThrowsAsync<IOException>(() => Run(Request(), cache, _ =>
        {
            calls++;
            return Task.CompletedTask;
        }));
        Assert.Equal(0, calls);
    }

    [RedisFact]
    public async Task LateCompletionAndCleanupLeaveTheNewResultReplayable()
    {
        using var connection = await ConnectAsync();
        foreach (var fail in new[] { false, true })
        {
            var cache = Cache(connection);
            var key = RequestFingerprint.ComputeScope("anonymous", "POST", "/api/orders", "order");
            var failure = new InvalidOperationException("Old operation failed");
            async Task OldOperation(HttpContext context)
            {
                var pending = await cache.GetAsync<IdempotencyRecord>(key);
                Assert.NotNull(pending);
                Assert.True(await cache.CompareExchangeAsync(key, pending, pending, TimeSpan.FromMilliseconds(50)));
                await Task.Delay(150);
                await Run(Request(), cache, c => c.Response.WriteAsync("new"));
                if (fail) throw failure;
                await context.Response.WriteAsync("old");
            }

            var error = await Record.ExceptionAsync(() => Run(Request(), cache, OldOperation));
            if (fail) Assert.Same(failure, error);
            else Assert.Null(error);
            var replay = Request();
            await Run(replay, cache, _ => throw new InvalidOperationException("Unexpected duplicate execution"));
            replay.Response.Body.Position = 0;
            using var reader = new StreamReader(replay.Response.Body);
            Assert.Equal("new", await reader.ReadToEndAsync());
        }
    }

    [Fact]
    public async Task CacheFailureAfterExecutionPreservesSuccessOrOriginalException()
    {
        var cache = new InMemoryCacheRepository { FailCompareExchange = true };
        var success = Request();
        await Run(success, cache, c => c.Response.WriteAsync("saved"));
        Assert.Equal(5, success.Response.Body.Length);

        var failure = new InvalidOperationException("Business failure");
        var other = Request();
        other.Request.Headers[IdempotencyMiddleware.HeaderName] = "other";
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Run(other, cache, _ => throw failure)));
    }
}
