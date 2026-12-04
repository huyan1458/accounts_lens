using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using AccountsLens.Application.Api;
using AccountsLens.Application.Options;
using AccountsLens.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Auth;

/// <summary>
/// Cookie Session 认证处理器：从 Cookie 取会话标识 → Redis 会话 → ClaimsPrincipal，
/// 每次认证成功滑动续期。Challenge/Forbid 输出统一错误 envelope（401/403）。
/// </summary>
public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ISessionStore sessions,
    IOptions<AuthOptions> authOptions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AccountsLensSession";

    private AuthOptions AuthOptions => authOptions.Value;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var sessionId = Request.Cookies[AuthOptions.CookieName];
        if (string.IsNullOrEmpty(sessionId))
        {
            return AuthenticateResult.NoResult();
        }

        var session = await sessions.GetAndRefreshAsync(sessionId,
            TimeSpan.FromHours(AuthOptions.SessionIdleTimeoutHours),
            SessionClient.Identify(Request.Headers.UserAgent.ToString()));
        if (session is null)
        {
            return AuthenticateResult.NoResult();
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString()),
                new Claim(ClaimTypes.Email, session.Email),
                new Claim(ClaimTypes.Role, session.Role),
                new Claim(HttpContextCurrentUser.SessionIdClaimType, sessionId)
            ],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(
            new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        return ApiResults.WriteErrorAsync(Context, HttpStatusCode.Unauthorized,
            ErrorCode.AuthenticationRequired, "未登录或会话已过期");
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        return ApiResults.WriteErrorAsync(Context, HttpStatusCode.Forbidden,
            ErrorCode.PermissionDenied, "权限不足");
    }
}
