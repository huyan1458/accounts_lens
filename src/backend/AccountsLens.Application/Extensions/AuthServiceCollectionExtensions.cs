using AccountsLens.Application.Auth;
using AccountsLens.Application.Options;
using AccountsLens.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace AccountsLens.Application.Extensions;

public static class AuthServiceCollectionExtensions
{
    /// <summary>
    /// 注册 Cookie Session 认证授权（specs/backend/api-design.md「认证与会话」）：AuthOptions、Redis 会话存储、
    /// 当前身份访问器、Session 认证方案与角色授权策略，并接入 ContractJson 全局 JSON 约定。
    /// </summary>
    public static IServiceCollection AddApplicationAuth(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.ConfigureHttpJsonOptions(options => ContractJson.Apply(options.SerializerOptions));

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddSingleton<RedisSessionStore>();
        services.AddSingleton<ISessionStore>(provider => provider.GetRequiredService<RedisSessionStore>());

        services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
                SessionAuthenticationHandler.SchemeName, null);

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.PlatformAdmin,
                policy => policy.RequireRole(nameof(UserRole.PlatformAdmin)))
            .AddPolicy(AuthPolicies.SystemMaintenance,
                policy => policy.RequireRole(nameof(UserRole.SystemMaintenance)));

        return services;
    }
}
