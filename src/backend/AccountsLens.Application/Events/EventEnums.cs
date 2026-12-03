namespace AccountsLens.Application.Events;

/// <summary>
/// 审计动作（specs/backend/logging-security.md「审计与安全事件受控值」）。写入边界统一转换为 SCREAMING_SNAKE_CASE。
/// </summary>
public enum AuditAction
{
    UserCreated
}

/// <summary>
/// 安全事件类型。写入边界统一转换为 SCREAMING_SNAKE_CASE。
/// </summary>
public enum SecurityEventType
{
    LoginSucceeded,
    LoginFailed,
    Logout
}

/// <summary>
/// 审计资源类型。写入边界统一转换为 PascalCase（即成员名原样）。
/// </summary>
public enum AuditResourceType
{
    User
}

/// <summary>
/// 事件结果。写入边界统一转换为 SCREAMING_SNAKE_CASE（SUCCESS / DENIED / FAILURE）。
/// </summary>
public enum EventResult
{
    Success,
    Denied,
    Failure
}
