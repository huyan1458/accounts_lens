namespace AccountsLens.Application.Auth;

/// <summary>
/// 角色授权策略名。策略基于会话中的角色 Claim（PascalCase 成员名）。
/// </summary>
public static class AuthPolicies
{
    public const string PlatformAdmin = nameof(PlatformAdmin);

    public const string SystemMaintenance = nameof(SystemMaintenance);
}
