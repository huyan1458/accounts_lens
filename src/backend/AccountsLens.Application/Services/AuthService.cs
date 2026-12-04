using System.Net;
using System.Text.Json;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Events;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Contracts.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Services;

internal sealed class AuthService(
    IRepository<UserEntity, Guid> repository,
    ISessionStore sessions,
    LoginTotpService totp,
    ICacheRepository cache,
    IEventService events,
    ICurrentUser currentUser,
    IOptions<AuthOptions> options,
    ILogger<AuthService> logger)
    : ServiceBase<UserEntity, Guid>(repository), IAuthService
{
    internal const int PasswordChangeWindowSeconds = 60;

    public async Task<PasswordLoginResult?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default,
        IPAddress? remoteAddress = null, SessionClient? client = null)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await Repository.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        // 用户不存在时仍以哑哈希完成一次校验，避免通过响应时序探测账号是否存在。
        var passwordValid = PasswordHasher.Verify(request.Password,
            user?.PasswordHash ?? PasswordHasher.DummyHash);
        if (user is null || !passwordValid)
        {
            await RecordLoginFailureAsync(cancellationToken);
            return null;
        }

        if (user.LoginTotpBindingId is { } bindingId)
            return new PasswordLoginResult(Challenge: await totp.IssueLoginAsync(user, bindingId));

        var session = await CreateSessionAsync(user, LoginMethod.Password, remoteAddress, client, cancellationToken);
        return session is null ? null : new PasswordLoginResult(Session: session);
    }

    public async Task<LoginResult> CompleteTotpLoginAsync(CompleteTotpLoginRequest request,
        IPAddress? remoteAddress, SessionClient? client, CancellationToken cancellationToken)
    {
        try
        {
            var user = await totp.AcceptLoginAsync(request, cancellationToken);
            return await CreateSessionAsync(user, LoginMethod.Password, remoteAddress, client, cancellationToken) ??
                throw new LoginTotpException(LoginTotpFailure.FlowInvalid);
        }
        catch (LoginTotpException error) when (error.Reason == LoginTotpFailure.InvalidCode)
        {
            await RecordLoginFailureAsync(cancellationToken);
            throw;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);
        }
    }

    internal async Task<LoginResult?> CreateSessionAsync(UserEntity user, LoginMethod method,
        IPAddress? remoteAddress, SessionClient? client, CancellationToken cancellationToken)
    {
        var source = LoginEventSource.From(method, remoteAddress);
        var now = DateTimeOffset.UtcNow;
        var session = new AuthSession(user.Id, user.Email, user.Role.ToString(),
            now, source.Method, source.Network, client?.Device, client?.Browser, now.ToUnixTimeMilliseconds());
        var sessionId = await sessions.CreateAsync(session,
            TimeSpan.FromHours(options.Value.SessionIdleTimeoutHours));
        try
        {
            // Recheck the password and factor binding before publishing a new password session.
            if (method == LoginMethod.Password && !await Repository.AnyAsync(
                    candidate => candidate.Id == user.Id && candidate.PasswordHash == user.PasswordHash &&
                        candidate.LoginTotpBindingId == user.LoginTotpBindingId,
                    cancellationToken))
            {
                await sessions.RemoveAsync(sessionId);
                await RecordLoginFailureAsync(cancellationToken);
                return null;
            }

            await events.SecurityAsync(SecurityEventType.LoginSucceeded, EventResult.Success,
                actorUserId: user.Id, actorRole: user.Role.ToString(),
                loginSource: source,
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

    private async Task RecordLoginFailureAsync(CancellationToken cancellationToken)
    {
        await events.SecurityAsync(SecurityEventType.LoginFailed, EventResult.Denied,
            cancellationToken: cancellationToken);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task LogoutAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        await sessions.RemoveAsync(sessionId);
        await events.SecurityAsync(SecurityEventType.Logout, EventResult.Success,
            cancellationToken: cancellationToken);
        await SaveChangesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<ActiveSessionInfo>> ListActiveSessionsAsync(Guid userId, string currentSessionId,
        CancellationToken cancellationToken) => sessions.ListActiveAsync(userId, currentSessionId, cancellationToken);

    public async Task<SessionRevocation> RevokeOtherSessionAsync(Guid userId, string currentSessionId, Guid id,
        CancellationToken cancellationToken)
    {
        var result = await sessions.RevokeOtherAsync(userId, currentSessionId, id, cancellationToken);
        if (result == SessionRevocation.Revoked)
        {
            await events.SecurityAsync(SecurityEventType.SessionRevoked, EventResult.Success,
                cancellationToken: cancellationToken);
            await SaveChangesAsync(cancellationToken);
        }

        return result;
    }

    public async Task<int> RevokeOtherSessionsAsync(Guid userId, string currentSessionId, CancellationToken cancellationToken)
    {
        var revokedCount = await sessions.RevokeOthersAsync(userId, currentSessionId, cancellationToken);
        if (revokedCount > 0)
        {
            await events.SecurityAsync(SecurityEventType.OtherSessionsRevoked, EventResult.Success,
                details: JsonSerializer.Serialize(new { revokedCount }), cancellationToken: cancellationToken);
            await SaveChangesAsync(cancellationToken);
        }

        return revokedCount;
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

    public async Task<PasswordChangeResult> ChangePasswordAsync(ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId || currentUser.SessionId is not { } sessionId)
        {
            return new(PasswordChangeStatus.UserNotFound);
        }

        if (await cache.IncrementAsync($"password-change-attempts:{userId:N}",
                TimeSpan.FromSeconds(PasswordChangeWindowSeconds)) > 5)
        {
            return new(PasswordChangeStatus.RateLimited);
        }

        var user = await Repository.FindAsync(userId, cancellationToken);
        if (user is null)
        {
            return new(PasswordChangeStatus.UserNotFound);
        }

        if (!PasswordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            await events.SecurityAsync(SecurityEventType.PasswordChangeFailed, EventResult.Denied,
                cancellationToken: cancellationToken);
            await SaveChangesAsync(cancellationToken);
            return new(PasswordChangeStatus.IncorrectPassword);
        }

        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await events.SecurityAsync(SecurityEventType.PasswordChanged, EventResult.Success,
            cancellationToken: cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        // Once the write starts, complete it and revoke sessions independently of the HTTP request.
        await SaveChangesAsync(CancellationToken.None);

        try
        {
            var revokedCount = await RevokeOtherSessionsAsync(userId, sessionId, CancellationToken.None);
            return new(PasswordChangeStatus.Changed, revokedCount);
        }
        catch (Exception exception)
        {
            logger.LogWarning("Could not complete session revocation after password change for user {UserId} ({ErrorType})",
                userId, exception.GetType().Name);
            return new(PasswordChangeStatus.SessionRevocationIncomplete);
        }
    }

    private static CurrentUserResponse Map(UserEntity user)
    {
        return new CurrentUserResponse(user.Id, user.Email, user.DisplayName, user.Role);
    }
}
