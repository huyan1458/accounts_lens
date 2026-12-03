using System.Buffers.Text;
using System.Security.Cryptography;
using AccountsLens.Application.Persistence.Caching;

namespace AccountsLens.Application.Auth;

/// <summary>
/// 基于 <see cref="ICacheRepository"/> 的 Redis 会话存储；键自动带全局 KeyPrefix。
/// </summary>
public sealed class RedisSessionStore(ICacheRepository cache) : ISessionStore
{
    public async Task<string> CreateAsync(AuthSession session, TimeSpan ttl)
    {
        var sessionId = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        await cache.SetAsync(Key(sessionId), session, ttl);
        return sessionId;
    }

    public Task<AuthSession?> GetAsync(string sessionId)
    {
        return cache.GetAsync<AuthSession>(Key(sessionId));
    }

    public Task RefreshAsync(string sessionId, AuthSession session, TimeSpan ttl)
    {
        return cache.SetAsync(Key(sessionId), session, ttl);
    }

    public Task<bool> RemoveAsync(string sessionId)
    {
        return cache.RemoveAsync(Key(sessionId));
    }

    private static string Key(string sessionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        return $"session:{sessionId}";
    }
}
