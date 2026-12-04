using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Caching;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace AccountsLens.Application.Extensions;

public static class RedisServiceCollectionExtensions
{
    public static IServiceCollection AddRedisCache(this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'Redis' is required.");
        }

        ConfigurationOptions redisConfiguration;
        try
        {
            redisConfiguration = ConfigurationOptions.Parse(connectionString);
            if (redisConfiguration.EndPoints.Count == 0)
            {
                throw new InvalidOperationException("Connection string 'Redis' must specify at least one endpoint.");
            }
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception)
        {
            // Do not echo the connection string value: it may carry a password.
            throw new InvalidOperationException("Connection string 'Redis' has an invalid format.");
        }

        services.AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IConnectionMultiplexer>(provider =>
        {
            var settings = provider.GetRequiredService<IOptions<RedisOptions>>().Value;
            redisConfiguration.ConnectTimeout = settings.ConnectTimeoutSeconds * 1000;
            redisConfiguration.SyncTimeout = settings.SyncTimeoutSeconds * 1000;
            redisConfiguration.IncludeDetailInExceptions = false;
            return ConnectionMultiplexer.Connect(redisConfiguration);
        });
        services.AddSingleton<ICacheRepository, RedisCacheRepository>();

        return services;
    }
}
