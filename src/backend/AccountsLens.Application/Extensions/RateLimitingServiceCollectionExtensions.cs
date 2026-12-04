using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using AccountsLens.Application.Api;
using AccountsLens.Application.Options;
using AccountsLens.Contracts;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AccountsLens.Application.Extensions;

public static class RateLimitingServiceCollectionExtensions
{
    public const string LoginPolicyName = "login";
    internal const string LoginTotpPolicyName = "login-totp";

    public static IServiceCollection AddApplicationRateLimiting(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<RateLimitOptions>()
            .Bind(configuration.GetSection(RateLimitOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            foreach (var policy in new[] { LoginPolicyName, LoginTotpPolicyName, "passkey-options", "passkey-finish" })
                options.AddPolicy(policy, context =>
                {
                    var settings = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
                    var partitionKey = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ =>
                        new FixedWindowRateLimiterOptions
                        {
                            AutoReplenishment = true,
                            PermitLimit = settings.LoginPermitLimit * (policy == "passkey-options" ? 4 : 1),
                            QueueLimit = 0,
                            Window = TimeSpan.FromSeconds(settings.LoginWindowSeconds)
                        });
                });
            options.OnRejected = async (context, cancellationToken) =>
            {
                var settings = context.HttpContext.RequestServices
                    .GetRequiredService<IOptions<RateLimitOptions>>().Value;
                context.HttpContext.Response.Headers.RetryAfter =
                    settings.LoginWindowSeconds.ToString(CultureInfo.InvariantCulture);
                await ApiResults.WriteErrorAsync(context.HttpContext,
                    HttpStatusCode.TooManyRequests, ErrorCode.RateLimitExceeded,
                    "登录请求过于频繁，请稍后再试");
            };
        });

        return services;
    }
}
