using AccountsLens.Application.Options;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace AccountsLens.Application.HealthChecks;

public static class HealthCheckExtensions
{
    private const string ReadyTag = "ready";

    public static IServiceCollection AddApplicationHealthChecks(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<HealthChecksOptions>()
            .Bind(configuration.GetSection(HealthChecksOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHealthChecks()
            .AddCheck<PostgresReadinessHealthCheck>("postgres", tags: [ReadyTag])
            .AddCheck<RedisReadinessHealthCheck>("redis", tags: [ReadyTag]);
        return services;
    }

    public static IEndpointRouteBuilder MapApplicationHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        var readiness = new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(ReadyTag)
        };
        endpoints.MapHealthChecks("/health/ready", readiness);
        endpoints.MapHealthChecks("/health", readiness);
        return endpoints;
    }
}
