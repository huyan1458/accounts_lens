using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Application.Persistence.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AccountsLens.Application.Extensions;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddPersistence(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'Postgres' is required.");
        }

        try
        {
            var parsed = new NpgsqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(parsed.Host) || string.IsNullOrWhiteSpace(parsed.Database))
            {
                throw new InvalidOperationException("Connection string 'Postgres' must specify Host and Database.");
            }
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("Connection string 'Postgres' has an invalid format.");
        }

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped(typeof(IRepository<,>), typeof(EfRepository<,>));
        services.AddScoped<ITransactionExecutor, EfTransactionExecutor>();

        services.AddDbContext<AccountsLensDbContext>((provider, options) =>
        {
            var settings = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            var connection = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Timeout = settings.ConnectionTimeoutSeconds,
                CommandTimeout = settings.CommandTimeoutSeconds,
                CancellationTimeout = 2000,
                IncludeErrorDetail = false,
                LogParameters = false,
                PersistSecurityInfo = false
            };
            options.UseNpgsql(connection.ConnectionString, npgsql =>
                    npgsql.SetPostgresVersion(17, 0)
                        .CommandTimeout(settings.CommandTimeoutSeconds)
                        .ExecutionStrategy(dependencies => new DatabaseExecutionStrategy(dependencies,
                            settings.MaxRetryCount, TimeSpan.FromSeconds(settings.MaxRetryDelaySeconds))))
                .UseSnakeCaseNamingConvention()
                .ReplaceService<IHistoryRepository, PostgresMigrationHistoryRepository>()
                .EnableSensitiveDataLogging(false)
                .EnableDetailedErrors(environment.IsDevelopment());
        });

        return services;
    }
}
