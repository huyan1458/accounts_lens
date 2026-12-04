using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using AccountsLens.Application.Options;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace AccountsLens.Application.Persistence.Caching;

public sealed class RedisCacheRepository(IConnectionMultiplexer multiplexer, IOptions<RedisOptions> options)
    : ICacheRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>
    /// 仅当锁值与令牌一致时才删除，避免误删他人持有的锁。
    /// </summary>
    private const string ReleaseLockScript = """
                                             if redis.call("get", KEYS[1]) == ARGV[1] then
                                                 return redis.call("del", KEYS[1])
                                             else
                                                 return 0
                                             end
                                             """;

    private const string RefreshJsonScript = """
        local value = redis.call("get", KEYS[1])
        if not value then
            return nil
        end
        local document = cjson.decode(value)
        local field = ARGV[2]
        local now = redis.call("time")
        local millis = now[1] * 1000 + math.floor(now[2] / 1000)
        if type(document[field]) ~= "number" or document[field] < millis then
            document[field] = millis
        end
        if ARGV[3] then
            for name, default in pairs(cjson.decode(ARGV[3])) do
                if document[name] == nil or document[name] == cjson.null then
                    document[name] = default
                end
            end
        end
        local updated = cjson.encode(document)
        if redis.call("set", KEYS[1], updated, "PX", ARGV[1], "XX") then
            return updated
        end
        return nil
        """;

    private const string IncrementScript = """
                                           local count = redis.call("incr", KEYS[1])
                                           if count == 1 then
                                               redis.call("pexpire", KEYS[1], ARGV[1])
                                           end
                                           return count
                                           """;

    private readonly string _keyPrefix = options.Value.KeyPrefix;

    private IDatabase Database => multiplexer.GetDatabase();

    public Task<bool> TryAddAsync<T>(string key, T value, TimeSpan expiry) =>
        Database.StringSetAsync(Prefix(key), JsonSerializer.Serialize(value, SerializerOptions),
            (Expiration)expiry, When.NotExists);

    public async Task<bool> CompareExchangeAsync<T>(string key, T expected, T? replacement, TimeSpan expiry)
        where T : class
    {
        const string script = """
            if redis.call('get', KEYS[1]) ~= ARGV[1] then return 0 end
            if #ARGV == 1 then return redis.call('del', KEYS[1]) end
            redis.call('psetex', KEYS[1], ARGV[3], ARGV[2])
            return 1
            """;
        var current = JsonSerializer.Serialize(expected, SerializerOptions);
        RedisValue[] args = replacement is null
            ? [current]
            : [current, JsonSerializer.Serialize(replacement, SerializerOptions), (long)expiry.TotalMilliseconds];
        return (long)await Database.ScriptEvaluateAsync(script, [Prefix(key)], args) == 1;
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        var value = await Database.StringGetAsync(Prefix(key));
        return value.HasValue ? JsonSerializer.Deserialize<T>(value.ToString(), SerializerOptions) : default;
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        var serialized = JsonSerializer.Serialize(value, SerializerOptions);
        return Database.StringSetAsync(Prefix(key), serialized, ToExpiration(expiry));
    }

    public Task<bool> RemoveAsync(string key)
    {
        return Database.KeyDeleteAsync(Prefix(key));
    }

    public Task<bool> ExistsAsync(string key)
    {
        return Database.KeyExistsAsync(Prefix(key));
    }

    public async Task<T?> RefreshJsonAsync<T>(string key, TimeSpan expiry, string timestampField, object? defaults = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(expiry, TimeSpan.FromMilliseconds(1));
        var milliseconds = expiry.Ticks / TimeSpan.TicksPerMillisecond;
        RedisValue[] args = defaults is null
            ? [milliseconds, timestampField]
            : [milliseconds, timestampField, JsonSerializer.Serialize(defaults, SerializerOptions)];
        var result = await Database.ScriptEvaluateAsync(RefreshJsonScript, [Prefix(key)], args);
        var value = (string?)result;
        return value is null ? default : JsonSerializer.Deserialize<T>(value, SerializerOptions);
    }

    public async Task<(T Value, TimeSpan Ttl)?> GetExpiringAsync<T>(string key) where T : class
    {
        var result = await Database.StringGetWithExpiryAsync(Prefix(key));
        return result.Expiry is { Ticks: > 0 } ttl && result.Value.HasValue &&
            JsonSerializer.Deserialize<T>(result.Value.ToString(), SerializerOptions) is { } value
            ? (value, ttl)
            : null;
    }

    public Task IndexAsync(string index, string member, TimeSpan ttl)
    {
        const string script = """
            local now = redis.call('time')
            local millis = now[1] * 1000 + math.floor(now[2] / 1000)
            local ttl = tonumber(ARGV[2])
            local expires = millis + ttl
            redis.call('zremrangebyscore', KEYS[1], '-inf', millis)
            local oldScore = redis.call('zscore', KEYS[1], ARGV[1])
            if not oldScore or tonumber(oldScore) < expires then
                redis.call('zadd', KEYS[1], expires, ARGV[1])
            end
            if redis.call('pttl', KEYS[1]) < ttl then
                redis.call('pexpireat', KEYS[1], expires)
            end
            """;
        var milliseconds = Math.Max(1, ttl.Ticks / TimeSpan.TicksPerMillisecond);
        return Database.ScriptEvaluateAsync(script, [Prefix(index)], [member, milliseconds]);
    }

    public async Task<string[]> ListIndexAsync(string index)
    {
        const string script = """
            local now = redis.call('time')
            local millis = now[1] * 1000 + math.floor(now[2] / 1000)
            redis.call('zremrangebyscore', KEYS[1], '-inf', millis)
            return redis.call('zrange', KEYS[1], 0, -1)
            """;
        return (string[])(await Database.ScriptEvaluateAsync(script, [Prefix(index)]))!;
    }

    public async IAsyncEnumerable<string> ScanKeysAsync(string prefix,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var pattern = Prefix(prefix).Replace("\\", "\\\\").Replace("*", "\\*")
            .Replace("?", "\\?").Replace("[", "\\[").Replace("]", "\\]") + "*";
        var database = Database.Database;
        foreach (var server in multiplexer.GetServers()
                     .Where(server => !server.IsReplica && server.ServerType is ServerType.Standalone or ServerType.Cluster))
        {
            await foreach (var key in server.KeysAsync(database, pattern).WithCancellation(cancellationToken))
            {
                yield return key.ToString()[_keyPrefix.Length..];
            }
        }
    }

    public async Task<long> IncrementAsync(string key, TimeSpan expiry)
    {
        var result = await Database.ScriptEvaluateAsync(IncrementScript,
            [Prefix(key)], [checked((long)expiry.TotalMilliseconds)]);
        return (long)result;
    }

    public async Task<T?> GetOrSetAsync<T>(string key, Func<Task<T?>> factory, TimeSpan? expiry = null)
    {
        var cached = await Database.StringGetAsync(Prefix(key));
        if (cached.HasValue)
        {
            return JsonSerializer.Deserialize<T>(cached.ToString(), SerializerOptions);
        }

        var value = await factory();
        if (value is not null)
        {
            await Database.StringSetAsync(Prefix(key), JsonSerializer.Serialize(value, SerializerOptions),
                ToExpiration(expiry));
        }

        return value;
    }

    public async Task<string?> AcquireLockAsync(string key, TimeSpan expiry)
    {
        var token = Guid.NewGuid().ToString("N");
        var acquired = await Database.StringSetAsync(Prefix(key), token, (Expiration)expiry, When.NotExists);
        return acquired ? token : null;
    }

    public async Task<bool> ReleaseLockAsync(string key, string token)
    {
        var result = await Database.ScriptEvaluateAsync(ReleaseLockScript,
            [Prefix(key)], [token]);
        return (long)result == 1;
    }

    private string Prefix(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return _keyPrefix + key;
    }

    /// <summary>
    /// SE.Redis 3.x 使用 <see cref="Expiration"/> 表达过期；null 映射为 Default（写入时不设置过期）。
    /// </summary>
    private static Expiration ToExpiration(TimeSpan? expiry)
    {
        return expiry.HasValue ? (Expiration)expiry.Value : Expiration.Default;
    }
}
