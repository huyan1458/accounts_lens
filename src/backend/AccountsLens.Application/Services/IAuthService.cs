using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Services;

/// <summary>
/// 认证用例服务（事务边界）。会话标识只在服务端与 Cookie 之间传递；
/// 本服务的返回值与参数不得将会话标识写入日志或响应体。
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// 校验邮箱密码并创建服务端会话。失败抛出 401 INVALID_CREDENTIALS 的 ApiException，
    /// 并记录 LoginFailed 安全事件；成功记录 LoginSucceeded。
    /// </summary>
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 使会话失效并记录 Logout 安全事件。
    /// </summary>
    Task LogoutAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 读取当前身份（以数据库为准，角色变更即时生效）；无有效身份返回 null。
    /// </summary>
    Task<CurrentUserResponse?> GetCurrentUserAsync(CancellationToken cancellationToken = default);
}

public sealed record LoginResult(string SessionId, CurrentUserResponse User);
