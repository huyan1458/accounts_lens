using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using AccountsLens.Application.Persistence.Caching;

namespace AccountsLens.Application.Tests.Support;

/// <summary>
/// ICacheRepository 的内存实现，语义与 RedisCacheRepository 对齐
/// （过期惰性清除、锁令牌校验），供 TestServer 测试替代真实 Redis。
/// </summary>
public sealed class InMemoryCacheRepository : ICacheRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public bool FailReservation { get; init; }

    public Task<bool> TryAddAsync<T>(string key, T value, TimeSpan expiry)
    {
        if (FailReservation) throw new IOException("Simulated cache outage");
        TryGetLive(key, out _);
        return Task.FromResult(_entries.TryAdd(key, new Entry(JsonSerializer.Serialize(value, SerializerOptions), ExpireAt(expiry))));
    }

    public bool FailCompareExchange { get; init; }

    public Task<bool> CompareExchangeAsync<T>(string key, T expected, T? replacement, TimeSpan expiry)
        where T : class
    {
        if (FailCompareExchange) throw new IOException("Simulated cache outage");
        if (!TryGetLive(key, out var entry) || entry.Value != JsonSerializer.Serialize(expected, SerializerOptions))
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(replacement is null
            ? _entries.TryRemove(new KeyValuePair<string, Entry>(key, entry))
            : _entries.TryUpdate(key, new Entry(JsonSerializer.Serialize(replacement, SerializerOptions), ExpireAt(expiry)), entry));
    }

    public Task<T?> GetAsync<T>(string key)
    {
        if (!TryGetLive(key, out var entry))
        {
            return Task.FromResult(default(T));
        }

        return Task.FromResult(JsonSerializer.Deserialize<T>(entry.Value, SerializerOptions));
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        _entries[key] = new Entry(JsonSerializer.Serialize(value, SerializerOptions), ExpireAt(expiry));
        return Task.CompletedTask;
    }

    public Task<bool> RemoveAsync(string key)
    {
        return Task.FromResult(_entries.TryRemove(key, out _));
    }

    public Task<bool> ExistsAsync(string key)
    {
        return Task.FromResult(TryGetLive(key, out _));
    }

    public Task<T?> GetAndExtendExpiryAsync<T>(string key, TimeSpan expiry)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(expiry, TimeSpan.FromMilliseconds(1));
        while (TryGetLive(key, out var entry))
        {
            if (_entries.TryUpdate(key, entry with { ExpireAt = ExpireAt(expiry) }, entry))
            {
                return Task.FromResult(JsonSerializer.Deserialize<T>(entry.Value, SerializerOptions));
            }
        }

        return Task.FromResult(default(T));
    }

    public Task<long> IncrementAsync(string key, TimeSpan expiry)
    {
        while (true)
        {
            if (TryGetLive(key, out var entry))
            {
                var value = JsonSerializer.Deserialize<long>(entry.Value) + 1;
                if (_entries.TryUpdate(key, entry with { Value = JsonSerializer.Serialize(value) }, entry))
                {
                    return Task.FromResult(value);
                }
            }
            else if (_entries.TryAdd(key, new Entry("1", ExpireAt(expiry))))
            {
                return Task.FromResult(1L);
            }
        }
    }

    public async Task<T?> GetOrSetAsync<T>(string key, Func<Task<T?>> factory, TimeSpan? expiry = null)
    {
        if (TryGetLive(key, out var entry))
        {
            return JsonSerializer.Deserialize<T>(entry.Value, SerializerOptions);
        }

        var value = await factory();
        if (value is not null)
        {
            await SetAsync(key, value, expiry);
        }

        return value;
    }

    public Task<string?> AcquireLockAsync(string key, TimeSpan expiry)
    {
        TryGetLive(key, out _);
        var token = Guid.NewGuid().ToString("N");
        var acquired = _entries.TryAdd(key, new Entry(token, ExpireAt(expiry)));
        return Task.FromResult(acquired ? token : null);
    }

    public Task<bool> ReleaseLockAsync(string key, string token)
    {
        if (!TryGetLive(key, out var entry) || entry.Value != token)
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(_entries.TryRemove(new KeyValuePair<string, Entry>(key, entry)));
    }

    private bool TryGetLive(string key, out Entry entry)
    {
        while (_entries.TryGetValue(key, out entry!))
        {
            if (entry.ExpireAt is null || entry.ExpireAt > DateTimeOffset.UtcNow)
            {
                return true;
            }

            if (_entries.TryRemove(new KeyValuePair<string, Entry>(key, entry)))
            {
                break;
            }
        }
        return false;
    }

    private static DateTimeOffset? ExpireAt(TimeSpan? expiry)
    {
        return expiry.HasValue ? DateTimeOffset.UtcNow.Add(expiry.Value) : null;
    }

    private sealed record Entry(string Value, DateTimeOffset? ExpireAt);
}
