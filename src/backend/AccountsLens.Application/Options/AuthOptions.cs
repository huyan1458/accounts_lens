using System.ComponentModel.DataAnnotations;

namespace AccountsLens.Application.Options;

/// <summary>
/// Cookie Session 认证配置（specs/backend/api-design.md「认证与会话」）。非法参数阻止启动。
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// 会话 Cookie 名称。值为服务端会话标识，不得出现在响应体、URL 或日志中。
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public string CookieName { get; init; } = "accounts-lens.session";

    /// <summary>
    /// 会话空闲超时（小时），每次认证访问滑动续期。
    /// </summary>
    [Range(1, 720)]
    public int SessionIdleTimeoutHours { get; init; } = 12;

    /// <summary>
    /// 额外可信 Origin 列表（scheme://host[:port] 精确匹配），用于开发代理等跨端口场景；
    /// 与请求 Host 相同的 Origin 始终可信。
    /// </summary>
    public string[] TrustedOrigins { get; init; } = [];
}
