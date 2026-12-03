using AccountsLens.Application.Extensions;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace AccountsLens.Application.Tests;

public class MigrationInitializationTests
{
    [PostgresFact]
    public async Task PendingMigrationIsAppliedExactlyOnce()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = CreateApplication(database.ConnectionString);
        await app.InitializeDatabaseAsync();
        Assert.Equal(true, await database.ScalarAsync(
            "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'startup_migration_probe')"));
        await app.InitializeDatabaseAsync();
        Assert.Equal(1L, await database.ScalarAsync("SELECT COUNT(*) FROM \"__EFMigrationsHistory\""));
    }

    [PostgresFact]
    public async Task FailedMigrationPropagatesAndIsNotMarkedApplied()
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.ScalarAsync("CREATE TABLE startup_migration_probe (id integer PRIMARY KEY)");
        await using var app = CreateApplication(database.ConnectionString);
        await Assert.ThrowsAsync<PostgresException>(() => app.InitializeDatabaseAsync());
        Assert.Equal(0L, await database.ScalarAsync("SELECT COUNT(*) FROM \"__EFMigrationsHistory\""));
    }

    private static WebApplication CreateApplication(string connectionString)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<AccountsLensDbContext>(options => options
            .UseNpgsql(connectionString, postgres =>
                postgres.MigrationsAssembly(typeof(MigrationInitializationTests).Assembly.FullName))
            .UseSnakeCaseNamingConvention());
        return builder.Build();
    }
}

[DbContext(typeof(AccountsLensDbContext))]
[Migration("20261009000000_CreateStartupProbe")]
public sealed class StartupProbeMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("CREATE TABLE startup_migration_probe (id integer PRIMARY KEY)");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("startup_migration_probe");
}
