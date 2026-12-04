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

    private const string GetAndExtendExpiryScript = """
        local value = redis.call("get", KEYS[1])
        if value and redis.call("pexpire", KEYS[1], ARGV[1]) == 1 then
            return value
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

    public async Task<T?> GetAndExtendExpiryAsync<T>(string key, TimeSpan expiry)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(expiry, TimeSpan.FromMilliseconds(1));
        var result = await Database.ScriptEvaluateAsync(GetAndExtendExpiryScript,
            [Prefix(key)], [expiry.Ticks / TimeSpan.TicksPerMillisecond]);
        var value = (string?)result;
        return value is null ? default : JsonSerializer.Deserialize<T>(value, SerializerOptions);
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