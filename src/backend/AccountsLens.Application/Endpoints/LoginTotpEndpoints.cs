using System.Net;
using AccountsLens.Application.Api;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Extensions;
using AccountsLens.Application.Idempotency;
using AccountsLens.Application.Options;
using AccountsLens.Application.Services;
using AccountsLens.Contracts;
using AccountsLens.Contracts.Auth;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Endpoints;

internal static class LoginTotpEndpoints
{
    public static void MapLoginTotp(this RouteGroupBuilder auth)
    {
        var login = auth.MapGroup("/login").WithMetadata(new SensitiveResponse(), new IdempotencyMiddleware.Bypass());
        login.AddEndpointFilter(MapFailureAsync);
        login.MapPost("/totp", CompleteLoginAsync).AllowAnonymous()
            .WithRequestValidation<CompleteTotpLoginRequest>()
            .RequireRateLimiting(RateLimitingServiceCollectionExtensions.LoginTotpPolicyName);

        var settings = auth.MapGroup("/totp").RequireAuthorization()
            .WithMetadata(new SensitiveResponse(), new IdempotencyMiddleware.Bypass());
        settings.AddEndpointFilter(MapFailureAsync);
        settings.MapGet("", async (LoginTotpService service, CancellationToken ct) =>
            ApiResults.Ok(await service.StatusAsync(ct)));
        settings.MapPost("/setup", async (StartTotpSetupRequest request, LoginTotpService service, CancellationToken ct) =>
            ApiResults.Ok(await service.StartAsync(request, ct))).WithRequestValidation<StartTotpSetupRequest>();
        settings.MapPost("/enable", async (EnableLoginTotpRequest request, LoginTotpService service, CancellationToken ct) =>
            ApiResults.Ok(await service.EnableAsync(request, ct))).WithRequestValidation<EnableLoginTotpRequest>();
        settings.MapPost("/disable", async (DisableLoginTotpRequest request, LoginTotpService service, CancellationToken ct) =>
            ApiResults.Ok(await service.DisableAsync(request, ct))).WithRequestValidation<DisableLoginTotpRequest>();
    }

    private static async Task<IResult> CompleteLoginAsync(CompleteTotpLoginRequest request, IAuthService auth,
        HttpContext http, IOptions<AuthOptions> options, CancellationToken ct)
    {
        var result = await auth.CompleteTotpLoginAsync(request, http.Connection.RemoteIpAddress,
            SessionClient.Identify(http.Request.Headers.UserAgent.ToString()), ct);
        return AuthEndpoints.SignedIn(result, http, options.Value);
    }

    private static async ValueTask<object?> MapFailureAsync(EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (LoginTotpException error)
        {
            throw error.Reason switch
            {
                LoginTotpFailure.AuthenticationRequired => new ApiException(HttpStatusCode.Unauthorized,
                    ErrorCode.AuthenticationRequired, "未登录或会话已过期"),
                LoginTotpFailure.IncorrectPassword => new ApiException(HttpStatusCode.Forbidden,
                    ErrorCode.InvalidCredentials, "当前密码错误"),
                LoginTotpFailure.InvalidCode => new ApiException(HttpStatusCode.Forbidden,
                    ErrorCode.InvalidTotpCode, "验证码错误或已使用，请输入新的验证码"),
                LoginTotpFailure.AlreadyEnabled => new ApiException(HttpStatusCode.Conflict,
                    ErrorCode.TotpFlowInvalid, "已启用两步验证，请刷新状态"),
                LoginTotpFailure.FlowInvalid => new ApiException(HttpStatusCode.Conflict,
                    ErrorCode.TotpFlowInvalid, "验证流程已失效，请重新开始"),
                LoginTotpFailure.RateLimited => RateLimited(context.HttpContext),
                LoginTotpFailure.Unavailable => new ApiException(HttpStatusCode.ServiceUnavailable,
                    ErrorCode.LoginTotpUnavailable, "两步验证暂不可用，请稍后再试"),
                _ => new InvalidOperationException("Unknown login TOTP failure.")
            };
        }
    }

    private static ApiException RateLimited(HttpContext context)
    {
        context.Response.Headers.RetryAfter = "60";
        return new ApiException(HttpStatusCode.TooManyRequests, ErrorCode.RateLimitExceeded,
            "验证请求过于频繁，请稍后再试");
    }
}
