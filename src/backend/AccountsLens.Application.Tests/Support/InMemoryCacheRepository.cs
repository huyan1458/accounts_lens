using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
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
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, DateTimeOffset>> _indexes = new();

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

    public Task<T?> RefreshJsonAsync<T>(string key, TimeSpan expiry, string timestampField, object? defaults = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(expiry, TimeSpan.FromMilliseconds(1));
        while (TryGetLive(key, out var entry))
        {
            var document = JsonNode.Parse(entry.Value)!.AsObject();
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            document[timestampField] = Math.Max(document[timestampField]?.GetValue<long>() ?? 0, now);
            if (defaults is not null)
            {
                foreach (var (name, value) in JsonSerializer.SerializeToNode(defaults, SerializerOptions)!.AsObject())
                {
                    document[name] ??= value?.DeepClone();
                }
            }

            var updated = document.ToJsonString(SerializerOptions);
            if (_entries.TryUpdate(key, new Entry(updated, ExpireAt(expiry)), entry))
            {
                return Task.FromResult(JsonSerializer.Deserialize<T>(updated, SerializerOptions));
            }
        }

        return Task.FromResult(default(T));
    }

    public Task<(T Value, TimeSpan Ttl)?> GetExpiringAsync<T>(string key) where T : class
    {
        var now = DateTimeOffset.UtcNow;
        (T Value, TimeSpan Ttl)? result = TryGetLive(key, out var entry) &&
            entry.ExpireAt is { } expiry && expiry > now &&
            JsonSerializer.Deserialize<T>(entry.Value, SerializerOptions) is { } value
            ? (value, expiry - now)
            : null;
        return Task.FromResult(result);
    }

    public Func<Task>? BeforeIndexWriteAsync { get; set; }
    public bool FailIndexRead { get; set; }

    public async Task IndexAsync(string index, string member, TimeSpan ttl)
    {
        if (BeforeIndexWriteAsync is { } beforeWrite) await beforeWrite();
        var members = _indexes.GetOrAdd(index, _ => new ConcurrentDictionary<string, DateTimeOffset>());
        var expiresAt = DateTimeOffset.UtcNow.Add(ttl);
        members.AddOrUpdate(member, expiresAt, (_, existing) => existing > expiresAt ? existing : expiresAt);
    }

    public Task<string[]> ListIndexAsync(string index)
    {
        if (FailIndexRead) throw new IOException("Simulated session index outage");
        var now = DateTimeOffset.UtcNow;
        return Task.FromResult(_indexes.TryGetValue(index, out var members)
            ? members.Where(entry => entry.Value > now).Select(entry => entry.Key).ToArray()
            : []);
    }

    public async IAsyncEnumerable<string> ScanKeysAsync(string prefix,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        foreach (var key in _entries.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryGetLive(key, out _))
            {
                yield return key;
            }
        }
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
