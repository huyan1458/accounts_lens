using System.Net;
using System.Security.Cryptography;
using System.Text;
using AccountsLens.Application.Api;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Events;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Contracts;
using AccountsLens.Contracts.Vault;

namespace AccountsLens.Application.Services;

internal sealed class VaultUnlockService(ICacheRepository cache, ICurrentUser currentUser,
    VaultRepository repository, AccountsLensDbContext database, IEventService events, TimeProvider timeProvider)
{
    public const int AttemptWindowSeconds = 60;
    private static readonly TimeSpan UnlockLifetime = TimeSpan.FromMinutes(5);

    public async Task<VaultUnlockResult> UnlockAsync(UnlockVault request, CancellationToken cancellationToken)
    {
        var valid = await VerifyPasswordAsync(request.Password, cancellationToken);
        return await CompleteAsync(valid, "本站登录密码错误", cancellationToken);
    }

    public async Task<bool> VerifyPasswordAsync(string password, CancellationToken cancellationToken)
    {
        await CheckLimitAsync();
        var hash = await repository.FindPasswordHashAsync(currentUser.UserId!.Value, cancellationToken);
        return PasswordHasher.Verify(password, hash ?? PasswordHasher.DummyHash) && hash is not null;
    }

    internal async Task CheckLimitAsync()
    {
        var userId = currentUser.UserId!.Value;
        var count = await cache.IncrementAsync($"vault-unlock-attempts:{userId:N}",
            TimeSpan.FromSeconds(AttemptWindowSeconds));
        if (count > 5)
        {
            throw new ApiException(HttpStatusCode.TooManyRequests, ErrorCode.RateLimitExceeded,
                "验证请求过于频繁，请稍后再试");
        }
    }

    internal async Task<VaultUnlockResult> CompleteAsync(bool valid, string failure, CancellationToken cancellationToken)
    {
        await events.SecurityAsync(valid ? SecurityEventType.VaultUnlockSucceeded : SecurityEventType.VaultUnlockFailed,
            valid ? EventResult.Success : EventResult.Denied, cancellationToken: cancellationToken);
        await database.SaveChangesAsync(cancellationToken);

        if (!valid)
        {
            throw new ApiException(HttpStatusCode.Forbidden, ErrorCode.VaultUnlockFailed, failure);
        }

        var expiresAt = timeProvider.GetUtcNow().Add(UnlockLifetime);
        await cache.SetAsync(GrantKey(), expiresAt, UnlockLifetime);
        return new VaultUnlockResult(expiresAt);
    }

    public async Task<bool> IsUnlockedAsync()
    {
        var expiresAt = await cache.GetAsync<DateTimeOffset>(GrantKey());
        return expiresAt > timeProvider.GetUtcNow();
    }

    private string GrantKey()
    {
        var sessionId = currentUser.SessionId ?? throw new ApiException(HttpStatusCode.Unauthorized,
            ErrorCode.AuthenticationRequired, "未登录或会话已过期");
        var sessionHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sessionId)));
        return $"vault-unlock:{currentUser.UserId:N}:{sessionHash}";
    }
}
