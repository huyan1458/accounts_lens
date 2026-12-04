using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Persistence.Models;

/// <summary>
/// 安全事件（登录成功/失败、登出等）。只能由 EventService.SecurityAsync 写入
/// （specs/backend/logging-security.md「审计与安全事件受控值」）；EventType/Result 持久化为 SCREAMING_SNAKE_CASE。
/// </summary>
public class SecurityEventEntity
{
    // UUIDv7 时间有序，对主键索引插入局部性更友好；数据库不生成值。
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAt { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string Result { get; set; } = string.Empty;

    /// <summary>
    /// 事件涉及的用户；登录失败等无法确定身份的场景为 null。
    /// </summary>
    public Guid? ActorUserId { get; set; }

    /// <summary>
    /// 操作者角色字符串（PlatformAdmin / SystemMaintenance / Unknown），本期保持字符串。
    /// </summary>
    public string ActorRole { get; set; } = "Unknown";

    /// <summary>
    /// 自由格式上下文（spec 本期不纳入事件枚举），写入前必须完成敏感数据脱敏。
    /// </summary>
    public string? Details { get; set; }

    public LoginMethod? LoginMethod { get; set; }

    public string? SourceNetwork { get; set; }
}
