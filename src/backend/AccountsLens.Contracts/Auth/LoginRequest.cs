namespace AccountsLens.Contracts.Auth;

/// <summary>
/// 登录请求。密码仅存在于请求体，任何响应与日志均不得回显。
/// </summary>
public sealed record LoginRequest(string Email, string Password);
