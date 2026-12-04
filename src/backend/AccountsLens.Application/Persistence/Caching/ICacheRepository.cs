namespace AccountsLens.Application.Persistence.Caching;

/// <summary>
/// 通用缓存仓储，封装 Redis 字符串 KV 与分布式锁。
/// 所有键自动附加 <see cref="Options.RedisOptions.KeyPrefix"/> 前缀，调用方只传业务键。
/// 值统一以 JSON 序列化（camelCase、忽略 null，与 API 契约一致）。
/// StackExchange.Redis 的 IDatabase 不支持 CancellationToken，方法均不接收取消令牌。
/// </summary>
public interface ICacheRepository
{
    /// <summary>仅在键不存在时写入。</summary>
    Task<bool> TryAddAsync<T>(string key, T value, TimeSpan expiry);

    /// <summary>原子比较序列化值。匹配时替换并刷新期限，replacement 为 null 时删除。</summary>
    Task<bool> CompareExchangeAsync<T>(string key, T expected, T? replacement, TimeSpan expiry) where T : class;

    /// <summary>
    /// 读取并反序列化缓存值；键不存在或已过期返回 default。
    /// </summary>
    Task<T?> GetAsync<T>(string key);

    /// <summary>
    /// 写入缓存值；expiry 为 null 时不过期。
    /// </summary>
    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null);

    /// <summary>
    /// 删除键；返回是否实际删除了已存在的键。
    /// </summary>
    Task<bool> RemoveAsync(string key);

    Task<bool> ExistsAsync(string key);

    /// <summary>
    /// 原子续期已有 JSON 对象，用 Redis 时间更新 Unix 毫秒字段，并补充缺失字段。
    /// 键不存在或已过期时返回 default。
    /// </summary>
    Task<T?> RefreshJsonAsync<T>(string key, TimeSpan expiry, string timestampField, object? defaults = null);

    /// <summary>读取有限期的值和剩余期限，不续期。</summary>
    Task<(T Value, TimeSpan Ttl)?> GetExpiringAsync<T>(string key) where T : class;

    /// <summary>添加索引成员。并发登记保留较晚的到期时间。</summary>
    Task IndexAsync(string index, string member, TimeSpan ttl);

    /// <summary>清理已到期成员并读取剩余成员。</summary>
    Task<string[]> ListIndexAsync(string index);

    /// <summary>增量遍历指定业务键前缀，仅用于兼容已有缓存数据。</summary>
    IAsyncEnumerable<string> ScanKeysAsync(string prefix, CancellationToken cancellationToken);

    /// <summary>原子递增，首次递增设置过期时间，后续递增沿用原窗口。</summary>
    Task<long> IncrementAsync(string key, TimeSpan expiry);

    /// <summary>
    /// 缓存回填：命中则返回缓存值，未命中调用 factory 写入后返回。
    /// factory 结果为 null 时不写入缓存。
    /// </summary>
    Task<T?> GetOrSetAsync<T>(string key, Func<Task<T?>> factory, TimeSpan? expiry = null);

    /// <summary>
    /// 尝试获取分布式锁（SET NX + 唯一令牌）；成功返回令牌，已被占用返回 null。
    /// 令牌用于 <see cref="ReleaseLockAsync"/> 校验持锁者，expiry 为锁的自动过期兜底。
    /// </summary>
    Task<string?> AcquireLockAsync(string key, TimeSpan expiry);

    /// <summary>
    /// 释放分布式锁；仅当令牌与持锁者一致时才删除，返回是否释放成功。
    /// </summary>
    Task<bool> ReleaseLockAsync(string key, string token);
}
