using System.Net;
using AccountsLens.Contracts;

namespace AccountsLens.Application.Api;

/// <summary>
/// 业务异常，由 <see cref="ApiExceptionMiddleware"/> 转换为带语义状态码的统一错误 envelope。
/// message 面向用户展示（简体中文），details 仅携带可公开的业务上下文，禁止包含敏感值。
/// </summary>
public sealed class ApiException(HttpStatusCode status, ErrorCode code, string message, object? details = null)
    : Exception(message)
{
    public HttpStatusCode Status { get; } = status;

    public ErrorCode Code { get; } = code;

    public object? Details { get; } = details;
}
