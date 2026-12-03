using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace AccountsLens.Application.Auth;

/// <summary>
/// 当前请求的认证身份（来自会话 Claims）。未认证时各属性为空，Role 回退 "Unknown"
/// （specs/backend/logging-security.md「审计与安全事件受控值」：事件中的 role 可能为 Unknown）。
/// </summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    string? Email { get; }

    /// <summary>
    /// 当前会话标识。仅用于服务端会话操作（如登出），禁止写入日志或响应体。
    /// </summary>
    string? SessionId { get; }

    string Role { get; }
}

public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    /// <summary>
    /// 会话标识的 Claim 类型。仅存于内存 Claims，不外发。
    /// </summary>
    public const string SessionIdClaimType = "accounts-lens.sid";

    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public Guid? UserId =>
        Guid.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? Email => User?.FindFirstValue(ClaimTypes.Email);

    public string? SessionId => User?.FindFirstValue(SessionIdClaimType);

    public string Role => User?.FindFirstValue(ClaimTypes.Role) ?? "Unknown";
}
