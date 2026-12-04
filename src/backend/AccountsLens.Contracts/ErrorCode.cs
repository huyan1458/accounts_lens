using System.Text.Json.Serialization;

namespace AccountsLens.Contracts;

/// <summary>
/// 统一错误码（specs/backend/api-design.md「错误码体系」）。成员使用 PascalCase，JSON 输出为
/// SCREAMING_SNAKE_CASE（如 InvalidCredentials → INVALID_CREDENTIALS）。
/// 新增成员属于契约变更，需同步前端契约生成结果。
/// </summary>
[JsonConverter(typeof(ScreamingSnakeCaseEnumConverter<ErrorCode>))]
public enum ErrorCode
{
    /// <summary>缺少有效会话，或会话已过期（401）。</summary>
    AuthenticationRequired,

    /// <summary>登录凭据错误（401）。</summary>
    InvalidCredentials,

    /// <summary>已认证但权限不足（403）。</summary>
    PermissionDenied,

    /// <summary>状态变更请求的 Origin 缺失或不可信（403，CSRF 防护）。</summary>
    InvalidOrigin,

    /// <summary>输入验证失败（400）。</summary>
    InvalidRequest,

    /// <summary>违反数据唯一性约束（409）。</summary>
    DataConflict,

    /// <summary>关联数据不存在或仍被引用（409）。</summary>
    ReferenceConflict,

    /// <summary>数据已被其他请求修改，乐观并发冲突（409）。</summary>
    ConcurrencyConflict,

    /// <summary>请求超过登录接口限流阈值（429）。</summary>
    RateLimitExceeded,

    /// <summary>幂等键已被不同资源 ID、查询参数或正文的请求占用（409，specs/backend/api-design.md「HTTP 幂等请求边界」）。</summary>
    IdempotencyKeyReused,

    /// <summary>相同幂等键的请求正在执行中，尚未产生可重放结果（409）。</summary>
    IdempotencyKeyInProgress,

    /// <summary>未处理的服务器异常（500）。</summary>
    InternalError,

    VaultUnavailable,
    VaultLocked,
    VaultUnlockFailed,
    VaultAccountNotFound,
    VaultCredentialNotFound,
    VaultCredentialInUse,
    SessionNotFound,
    InvalidTotpCode,
    TotpFlowInvalid,
    LoginTotpUnavailable,

    /// <summary>密码已提交，但未确认其他会话全部撤销（503）。</summary>
    SessionRevocationIncomplete
}
