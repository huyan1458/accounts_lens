using AccountsLens.Application.Auth;
using AccountsLens.Application.Events;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Contracts.Auth;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Services;

public sealed class AuthService(
    IRepository<UserEntity, Guid> repository,
    ISessionStore sessions,
    IEventService events,
    ICurrentUser currentUser,
    IOptions<AuthOptions> options,
    ILogger<AuthService> logger)
    : ServiceBase<UserEntity, Guid>(repository), IAuthService
{
    public async Task<LoginResult?> LoginAsync(LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await Repository.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        // 用户不存在时仍以哑哈希完成一次校验，避免通过响应时序探测账号是否存在。
        var passwordValid = PasswordHasher.Verify(request.Password,
            user?.PasswordHash ?? PasswordHasher.DummyHash);
        if (user is null || !passwordValid)
        {
            await events.SecurityAsync(SecurityEventType.LoginFailed, EventResult.Denied,
                cancellationToken: cancellationToken);
            await SaveChangesAsync(cancellationToken);
            return null;
        }

        return await CreateSessionAsync(user, cancellationToken);
    }

    internal async Task<LoginResult> CreateSessionAsync(UserEntity user, CancellationToken cancellationToken)
    {
        var session = new AuthSession(user.Id, user.Email, user.Role.ToString(),
            DateTimeOffset.UtcNow);
        var sessionId = await sessions.CreateAsync(session,
            TimeSpan.FromHours(options.Value.SessionIdleTimeoutHours));
        try
        {
            await events.SecurityAsync(SecurityEventType.LoginSucceeded, EventResult.Success,
                actorUserId: user.Id, actorRole: user.Role.ToString(),
                cancellationToken: cancellationToken);
            await SaveChangesAsync(cancellationToken);

            return new LoginResult(sessionId, Map(user));
        }
        catch
        {
            // 清理独立于请求取消，保留原异常，不记录会话内容。
            try
            {
                await sessions.RemoveAsync(sessionId);
            }
            catch (Exception)
            {
                logger.LogError("Failed to revoke a new session after login failed");
            }

            throw;
        }
    }

    public async Task LogoutAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        await sessions.RemoveAsync(sessionId);
        await events.SecurityAsync(SecurityEventType.Logout, EventResult.Success,
            cancellationToken: cancellationToken);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(
        CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return null;
        }

        var user = await Repository.FindAsync(userId, cancellationToken);
        return user is null ? null : Map(user);
    }

    private static CurrentUserResponse Map(UserEntity user)
    {
        return new CurrentUserResponse(user.Id, user.Email, user.DisplayName, user.Role);
    }
}