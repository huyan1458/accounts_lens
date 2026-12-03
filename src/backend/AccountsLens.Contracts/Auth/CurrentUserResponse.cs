namespace AccountsLens.Contracts.Auth;

/// <summary>
/// 当前登录身份（登录成功响应与 GET /api/v1/auth/me 共用）。
/// 会话标识由 Cookie 承载，绝不出现在响应体中。
/// </summary>
public sealed record CurrentUserResponse(Guid Id, string Email, string DisplayName, UserRole Role);
