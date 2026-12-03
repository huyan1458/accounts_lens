namespace AccountsLens.Application.Auth;

/// <summary>
/// 服务端会话内容，整体序列化存储于 Redis（键 session:{sessionId}）。
/// Role 以枚举成员名字符串存储，避免枚举顺序调整破坏既有会话。
/// </summary>
public sealed record AuthSession(Guid UserId, string Email, string Role, DateTimeOffset CreatedAt);

/// <summary>
/// 服务端会话存储（Redis）。会话标识为 32 字节随机的 Base64Url 字符串，
/// 仅在 Cookie 与服务端存储之间传递，不进入响应体、URL 或日志。
/// </summary>
public interface ISessionStore
{
    /// <summary>
    /// 创建会话并返回新会话标识。
    /// </summary>
    Task<string> CreateAsync(AuthSession session, TimeSpan ttl);

    Task<AuthSession?> GetAsync(string sessionId);

    /// <summary>
    /// 滑动续期：以新 TTL 重写会话内容。
    /// </summary>
    Task RefreshAsync(string sessionId, AuthSession session, TimeSpan ttl);

    Task<bool> RemoveAsync(string sessionId);
}
