using AccountsLens.Application.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AccountsLens.Application.Tests.Support;

public static class RedisTestServices
{
    public static ServiceProvider Create(IDictionary<string, string?>? settings = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = "localhost:6379"
        };
        if (settings is not null)
        {
            foreach (var setting in settings)
            {
                values[setting.Key] = setting.Value;
            }
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRedisCache(configuration);
        return services.BuildServiceProvider(validateScopes: true);
    }
}
