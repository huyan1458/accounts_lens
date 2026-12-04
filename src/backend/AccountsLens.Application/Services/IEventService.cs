using AccountsLens.Application.Events;

namespace AccountsLens.Application.Services;

/// <summary>
/// 审计日志与安全事件的统一写入边界（specs/backend/logging-security.md「审计与安全事件受控值」）。
/// 除本服务外，生产代码不得直接创建或写入 AuditLogEntity / SecurityEventEntity。
/// 方法只登记实体，提交由调用方 Application Service 在事务边界末尾统一 SaveChanges。
/// </summary>
public interface IEventService
{
    /// <summary>
    /// 记录审计动作。actorUserId/actorRole 缺省取当前请求身份；登录等尚无会话的场景
    /// 需显式传入，匿名或系统操作显式传 null。
    /// </summary>
    Task AuditAsync(AuditAction action, AuditResourceType resourceType, string? resourceId,
        EventResult result, string? details = null, Guid? actorUserId = null,
        string? actorRole = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 记录安全事件。actorUserId/actorRole 缺省取当前请求身份；登录失败等场景显式传 null。
    /// </summary>
    Task SecurityAsync(SecurityEventType eventType, EventResult result, string? details = null,
        Guid? actorUserId = null, string? actorRole = null, LoginEventSource? loginSource = null,
        CancellationToken cancellationToken = default);
}
