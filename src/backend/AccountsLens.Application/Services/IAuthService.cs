using System.Net;
using AccountsLens.Application.Auth;
using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Services;

/// <summary>
/// 认证用例服务（事务边界）。会话标识只在服务端与 Cookie 之间传递；
/// 本服务的返回值与参数不得将会话标识写入日志或响应体。
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// 凭据无效时保存 LoginFailed 事件并返回 null。
    /// 成功时创建会话、保存 LoginSucceeded 事件并返回登录结果。
    /// </summary>
    Task<LoginResult?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default,
        IPAddress? remoteAddress = null, SessionClient? client = null);

    /// <summary>
    /// 使会话失效并记录 Logout 安全事件。
    /// </summary>
    Task LogoutAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 读取当前身份（以数据库为准，角色变更即时生效）；无有效身份返回 null。
    /// </summary>
    Task<CurrentUserResponse?> GetCurrentUserAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ActiveSessionInfo>> ListActiveSessionsAsync(Guid userId, string currentSessionId,
        CancellationToken cancellationToken);

    Task<SessionRevocation> RevokeOtherSessionAsync(Guid userId, string currentSessionId, Guid id,
        CancellationToken cancellationToken);

    Task RevokeOtherSessionsAsync(Guid userId, string currentSessionId, CancellationToken cancellationToken);
}

public sealed record LoginResult(string SessionId, CurrentUserResponse User);
