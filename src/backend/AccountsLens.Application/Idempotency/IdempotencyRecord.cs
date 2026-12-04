namespace AccountsLens.Application.Idempotency;

/// <summary>
/// Redis 中的幂等记录（键 idem:{scopeHash}，由 ICacheRepository 附加全局前缀）。
/// 每次执行以独立 Owner 占位，完成时原子替换为可重放结果。
/// Fingerprint 是请求规范化内容的 SHA-256——正文原文（可能含密码）绝不入库。
/// </summary>
public sealed record IdempotencyRecord
{
    public required string Fingerprint { get; init; }

    public Guid? Owner { get; init; }

    public bool Completed { get; init; }

    public int StatusCode { get; init; }

    public string? ContentType { get; init; }

    /// <summary>
    /// 登录等端点的 Set-Cookie 原值（specs/backend/api-design.md「HTTP 幂等请求边界」要求重放时恢复）。
    /// </summary>
    public string[]? SetCookie { get; init; }

    public string? CacheControl { get; init; }

    /// <summary>
    /// 响应正文的 Base64。
    /// </summary>
    public string? Body { get; init; }
}
