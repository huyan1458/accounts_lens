using System.ComponentModel.DataAnnotations;

namespace AccountsLens.Application.Options;

/// <summary>
/// Idempotency-Key 幂等边界配置（specs/backend/architecture.md「HTTP 幂等请求边界」）。非法参数阻止启动。
/// </summary>
public sealed class IdempotencyOptions
{
    public const string SectionName = "Idempotency";

    /// <summary>
    /// 成功响应的可重放时长（小时）。默认 12 小时，与会话空闲超时一致，
    /// 避免登录重放恢复已过期的会话 Cookie。
    /// </summary>
    [Range(1, 168)]
    public int StoredResponseTtlHours { get; init; } = 12;

    /// <summary>
    /// 执行中标记（分布式锁）的兜底过期秒数，防止崩溃后键永久占用。
    /// </summary>
    [Range(5, 300)]
    public int InProgressLockSeconds { get; init; } = 60;

    /// <summary>
    /// 可存储重放的响应正文上限（字节）；超限响应不存储、不占用幂等键。
    /// </summary>
    [Range(1024, 16 * 1024 * 1024)]
    public int MaxStoredResponseBytes { get; init; } = 1_000_000;
}
