using System.Net;
using AccountsLens.Application.Api;
using AccountsLens.Application.Options;
using AccountsLens.Contracts;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Auth;

/// <summary>
/// CSRF 防护（specs/backend/api-design.md「认证与会话」）：/api/ 下的状态变更请求必须携带可信
/// Origin——与请求 Host 相同，或位于 Auth:TrustedOrigins。缺失或不可信返回 403 INVALID_ORIGIN。
/// 未来的 Webhook 等签名认证端点属"等效防护"，应在注册时绕开本中间件路径。
/// </summary>
public sealed class OriginValidationMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Get, HttpMethods.Head, HttpMethods.Options, HttpMethods.Trace
    };

    public async Task InvokeAsync(HttpContext context, IOptions<AuthOptions> authOptions)
    {
        if (RequiresValidation(context.Request) &&
            !IsTrustedOrigin(context.Request, authOptions.Value))
        {
            await ApiResults.WriteErrorAsync(context, HttpStatusCode.Forbidden,
                ErrorCode.InvalidOrigin, "请求来源不可信");
            return;
        }

        await next(context);
    }

    private static bool RequiresValidation(HttpRequest request)
    {
        return !SafeMethods.Contains(request.Method) &&
               request.Path.StartsWithSegments("/api");
    }

    private static bool IsTrustedOrigin(HttpRequest request, AuthOptions options)
    {
        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin) ||
            !Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (string.Equals(uri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return options.TrustedOrigins.Any(trusted =>
            string.Equals(trusted, origin, StringComparison.OrdinalIgnoreCase));
    }
}
