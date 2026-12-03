using AccountsLens.Application.Options;

namespace AccountsLens.Application.Extensions;

public static class IdempotencyServiceCollectionExtensions
{
    /// <summary>
    /// 注册 Idempotency-Key 幂等边界配置（specs/backend/architecture.md「HTTP 幂等请求边界」）。
    /// 存储复用 ICacheRepository（Redis），中间件在认证授权之后注册。
    /// </summary>
    public static IServiceCollection AddApplicationIdempotency(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<IdempotencyOptions>()
            .Bind(configuration.GetSection(IdempotencyOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        return services;
    }
}
