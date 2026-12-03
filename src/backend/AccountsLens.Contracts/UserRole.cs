namespace AccountsLens.Contracts;

/// <summary>
/// 用户角色。普通契约枚举，JSON 输出为 camelCase（platformAdmin / systemMaintenance）。
/// 事件日志中的 role 字符串回退值 "Unknown" 不属于本枚举（specs/backend/logging-security.md「审计与安全事件受控值」）。
/// </summary>
public enum UserRole
{
    PlatformAdmin,
    SystemMaintenance
}
