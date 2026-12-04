namespace AccountsLens.Application.Persistence.Models;

/// <summary>
/// 审计日志。只能由 EventService.AuditAsync 写入（specs/backend/logging-security.md「审计与安全事件受控值」）；
/// Action/Result 持久化为 SCREAMING_SNAKE_CASE，ResourceType 为 PascalCase。
/// </summary>
public class AuditLogEntity
{
    // UUIDv7 时间有序，对主键索引插入局部性更友好；数据库不生成值。
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAt { get; set; }

    public string Action { get; set; } = string.Empty;

    public string ResourceType { get; set; } = string.Empty;

    public string? ResourceId { get; set; }

    public string Result { get; set; } = string.Empty;

    public Guid? ActorUserId { get; set; }

    /// <summary>
    /// 操作者角色字符串（PlatformAdmin / SystemMaintenance / Unknown），本期保持字符串。
    /// </summary>
    public string ActorRole { get; set; } = "Unknown";

    /// <summary>
    /// 自由格式上下文（spec 本期不纳入事件枚举），写入前必须完成敏感数据脱敏。
    /// </summary>
    public string? Details { get; set; }
}
