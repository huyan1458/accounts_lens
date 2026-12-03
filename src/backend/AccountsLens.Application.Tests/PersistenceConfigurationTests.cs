using AccountsLens.Application.Persistence;
using AccountsLens.Application.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AccountsLens.Application.Tests;

public class PersistenceConfigurationTests
{
    [Fact]
    public void ConfiguredTimeoutsReachTheDatabaseConnectionAndCommands()
    {
        using var services = PersistenceTestServices.Create(settings: new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=localhost;Database=probe;Username=unused;Cancellation Timeout=0",
            ["Database:ConnectionTimeoutSeconds"] = "7",
            ["Database:CommandTimeoutSeconds"] = "11"
        });
        using var scope = services.CreateScope();
        using var context = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
        Assert.Equal(7, context.Database.GetDbConnection().ConnectionTimeout);
        Assert.Equal(11, context.Database.GetCommandTimeout());
        var connection = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString());
        Assert.Equal(2000, connection.CancellationTimeout);
    }

    [Fact]
    public async Task TransientFailuresStopAfterTheConfiguredRetryLimit()
    {
        using var services = PersistenceTestServices.Create(settings: new Dictionary<string, string?>
        {
            ["Database:MaxRetryCount"] = "2",
            ["Database:MaxRetryDelaySeconds"] = "1"
        });
        using var scope = services.CreateScope();
        using var context = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
        var attempts = 0;
        await Assert.ThrowsAsync<RetryLimitExceededException>(() =>
            context.Database.CreateExecutionStrategy().ExecuteAsync(() =>
            {
                attempts++;
                return Task.FromException(new NpgsqlException("Simulated transient failure", new TimeoutException()));
            }));
        Assert.Equal(3, attempts);
    }

    [Theory]
    [InlineData("ConnectionTimeoutSeconds", "0")]
    [InlineData("CommandTimeoutSeconds", "0")]
    [InlineData("MaxRetryCount", "-1")]
    [InlineData("MaxRetryDelaySeconds", "0")]
    public void InvalidDatabaseSettingsFailBeforeAConnectionIsOpened(string setting, string value)
    {
        using var services = PersistenceTestServices.Create(settings: new Dictionary<string, string?>
        {
            [$"Database:{setting}"] = value
        });
        using var scope = services.CreateScope();
        Assert.Throws<OptionsValidationException>(() =>
            scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>());
    }

    [Fact]
    public void InvalidConnectionStringsDoNotExposeTheirValues()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
        {
            using var services = PersistenceTestServices.Create(settings: new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = "Host=localhost;Password=secret-password;UnknownKey=secret-value"
            });
            using var scope = services.CreateScope();
            using var context = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
            _ = context.Database.GetDbConnection();
        });
        Assert.DoesNotContain("secret-password", exception.ToString());
        Assert.DoesNotContain("secret-value", exception.ToString());
    }

    [Theory]
    [InlineData("Production", false)]
    [InlineData("Development", true)]
    public void DiagnosticsNeverExposeParametersAndDetailedErrorsAreDevelopmentOnly(
        string environment, bool detailedErrors)
    {
        using var services = PersistenceTestServices.Create(environment, new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] =
                "Host=localhost;Database=probe;Username=unused;Include Error Detail=true;Log Parameters=true"
        });
        using var scope = services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AccountsLensDbContext>>();
        var core = options.FindExtension<CoreOptionsExtension>()!;
        Assert.False(core.IsSensitiveDataLoggingEnabled);
        Assert.Equal(detailedErrors, core.DetailedErrorsEnabled);
        using var context = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
        var connection = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString());
        Assert.False(connection.IncludeErrorDetail);
        Assert.False(connection.LogParameters);
    }
}
