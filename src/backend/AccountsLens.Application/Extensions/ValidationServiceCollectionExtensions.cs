using FluentValidation;
using AccountsLens.Application.Validation;

namespace AccountsLens.Application.Extensions;

public static class ValidationServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationValidation(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>(ServiceLifetime.Scoped, includeInternalTypes: true);
        // 将 Minimal API 正文绑定失败交给统一异常边界，避免生产环境返回空的 400。
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        return services;
    }

    public static RouteHandlerBuilder WithRequestValidation<TRequest>(this RouteHandlerBuilder endpoint)
        where TRequest : class
    {
        return endpoint.AddEndpointFilter<RequestValidationFilter<TRequest>>();
    }
}
