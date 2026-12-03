using System.Net;
using AccountsLens.Application.Api;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Events;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Contracts;
using AccountsLens.Contracts.Auth;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Services;

public sealed class AuthService(
    IRepository<UserEntity, Guid> repository,
    ISessionStore sessions,
    IEventService events,
    ICurrentUser currentUser,
    IOptions<AuthOptions> options)
    : ServiceBase<UserEntity, Guid>(repository), IAuthService
{
    public async Task<LoginResult> LoginAsync(LoginRequest request,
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
            throw new ApiException(HttpStatusCode.Unauthorized, ErrorCode.InvalidCredentials,
                "邮箱或密码错误");
        }

        var session = new AuthSession(user.Id, user.Email, user.Role.ToString(),
            DateTimeOffset.UtcNow);
        var sessionId = await sessions.CreateAsync(session,
            TimeSpan.FromHours(options.Value.SessionIdleTimeoutHours));
        await events.SecurityAsync(SecurityEventType.LoginSucceeded, EventResult.Success,
            actorUserId: user.Id, actorRole: user.Role.ToString(),
            cancellationToken: cancellationToken);
        await SaveChangesAsync(cancellationToken);

        return new LoginResult(sessionId, Map(user));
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