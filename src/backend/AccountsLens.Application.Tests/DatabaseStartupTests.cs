using AccountsLens.Application.Persistence;
using AccountsLens.Application.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AccountsLens.Application.Tests;

public class DatabaseStartupTests
{
    private const string MigrationLocksSql = """
        SELECT count(*) FROM pg_catalog.pg_locks
        WHERE locktype = 'advisory'
          AND database = (SELECT oid FROM pg_catalog.pg_database WHERE datname = current_database())
        """;

    private static async Task AssertAllMigrationsAppliedAsync(TestDatabase database)
    {
        var options = new DbContextOptionsBuilder<AccountsLensDbContext>()
            .UseNpgsql(database.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var context = new AccountsLensDbContext(options);
        var expected = context.Database.GetMigrations().ToArray();
        Assert.NotEmpty(expected);
        Assert.Equal(expected, await context.Database.GetAppliedMigrationsAsync());
    }

    [PostgresFact]
    public async Task ConcurrentColdStartsApplyEachMigrationOnce()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var gateConnection = new NpgsqlConnection(database.ConnectionString);
        await gateConnection.OpenAsync();
        await using var gate = new NpgsqlCommand("""
            SELECT pg_catalog.pg_advisory_lock(
                pg_catalog.hashtext('accounts-lens'), pg_catalog.hashtext('ef-migrations'))
            """, gateConnection);
        await gate.ExecuteNonQueryAsync();

        var settings = new Dictionary<string, string> { ["Database__CommandTimeoutSeconds"] = "15" };
        await using var first = new ApplicationProcess(database.ConnectionString, environmentOverrides: settings);
        await using var second = new ApplicationProcess(database.ConnectionString, environmentOverrides: settings);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!Equals(2L, await database.ScalarAsync(MigrationLocksSql + " AND NOT granted")))
        {
            await Task.Delay(50, timeout.Token);
        }

        Assert.False(first.HasStartedListening);
        Assert.False(second.HasStartedListening);
        Assert.Equal(true, await database.ScalarAsync("""
            SELECT pg_catalog.to_regclass('"__EFMigrationsHistory"') IS NULL
            """));

        await gateConnection.CloseAsync();
        await Task.WhenAll(first.WaitUntilListeningAsync(), second.WaitUntilListeningAsync());
        await AssertAllMigrationsAppliedAsync(database);
        Assert.Equal(0L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
        Assert.Equal(0L, await database.ScalarAsync(MigrationLocksSql));
    }

    [PostgresFact]
    public async Task UntrackedMigrationObjectPreventsStartupAndReleasesTheLock()
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.ScalarAsync("CREATE TABLE users (untracked integer)");

        await using (var failed = new ApplicationProcess(database.ConnectionString))
        {
            Assert.NotEqual(0, await failed.WaitForExitAsync());
            Assert.False(failed.HasStartedListening);
            Assert.Contains("42P07", failed.Output);
        }

        Assert.Equal(0L, await database.ScalarAsync("""SELECT count(*) FROM "__EFMigrationsHistory" """));
        Assert.Equal(0L, await database.ScalarAsync(MigrationLocksSql));
        await database.ScalarAsync("DROP TABLE users");

        await using var recovered = new ApplicationProcess(database.ConnectionString);
        await recovered.WaitUntilListeningAsync();
        await AssertAllMigrationsAppliedAsync(database);
    }

    [PostgresFact]
    public async Task StartupInitializesMigrationHistoryBeforeListeningAndCanRepeat()
    {
        foreach (var environment in new[] { "Development", "Staging", "Production" })
        {
            await using var database = await TestDatabase.CreateAsync();
            for (var attempt = 0; attempt < 2; attempt++)
            {
                await using var app = new ApplicationProcess(database.ConnectionString, environment,
                    new Dictionary<string, string>
                    {
                        ["DevelopmentSeed__RunOnStartup"] = (environment != "Development").ToString(),
                        ["DevelopmentSeed__AdminEmail"] = "seed@example.com",
                        ["DevelopmentSeed__AdminPassword"] = Guid.NewGuid().ToString("N")
                    });
                await app.WaitUntilListeningAsync();
                await AssertAllMigrationsAppliedAsync(database);
                Assert.Equal(0L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
            }
        }
    }

    [PostgresFact]
    public async Task DevelopmentSeedSkipsMissingConfigurationAndCreatesAnAccountOnlyOnce()
    {
        await using var database = await TestDatabase.CreateAsync();
        var settings = new Dictionary<string, string>
        {
            ["DevelopmentSeed__RunOnStartup"] = "true",
            ["DevelopmentSeed__AdminEmail"] = " Seed@Example.com ",
            ["DevelopmentSeed__AdminPassword"] = " ",
            ["DevelopmentSeed__AdminDisplayName"] = "First"
        };
        await using (var app = new ApplicationProcess(database.ConnectionString, "Development", settings))
        {
            await app.WaitUntilListeningAsync();
            Assert.Contains("Development seed skipped", app.Output);
            Assert.Equal(0L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
        }

        settings["DevelopmentSeed__AdminPassword"] = Guid.NewGuid().ToString("N");
        await using (var app = new ApplicationProcess(database.ConnectionString, "Development", settings))
        {
            await app.WaitUntilListeningAsync();
            Assert.Equal(1L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
        }

        settings["DevelopmentSeed__AdminEmail"] = "seed@example.com";
        settings["DevelopmentSeed__AdminDisplayName"] = "Replacement";
        await using var restarted = new ApplicationProcess(database.ConnectionString, "Development", settings);
        await restarted.WaitUntilListeningAsync();
        Assert.Equal(1L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
        Assert.Equal("First", await database.ScalarAsync("SELECT display_name FROM users WHERE email = 'seed@example.com'"));
        Assert.Equal(1L, await database.ScalarAsync("SELECT COUNT(*) FROM audit_logs WHERE action = 'USER_CREATED'"));
    }

    [PostgresFact]
    public async Task ConcurrentSeedersCommitOneUserAndOneAuditAndBothStart()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var setup = new ApplicationProcess(database.ConnectionString))
        {
            await setup.WaitUntilListeningAsync();
        }

        // 允许读取，等两个实例都尝试写入再释放锁，确保命中唯一约束竞争。
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var gate = new NpgsqlCommand("LOCK TABLE users IN SHARE MODE", connection, transaction);
        await gate.ExecuteNonQueryAsync();
        var settings = new Dictionary<string, string>
        {
            ["Database__CommandTimeoutSeconds"] = "30",
            ["DevelopmentSeed__RunOnStartup"] = "true",
            ["DevelopmentSeed__AdminEmail"] = "seed@example.com",
            ["DevelopmentSeed__AdminPassword"] = Guid.NewGuid().ToString("N")
        };
        await using var first = new ApplicationProcess(database.ConnectionString, "Development", settings);
        await using var second = new ApplicationProcess(database.ConnectionString, "Development", settings);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        const string waiting = """
            SELECT count(DISTINCT pid) FROM pg_locks
            WHERE database = (SELECT oid FROM pg_database WHERE datname = current_database())
              AND relation = 'users'::regclass AND mode = 'RowExclusiveLock' AND NOT granted
            """;
        while (!Equals(2L, await database.ScalarAsync(waiting)))
        {
            await Task.Delay(50, timeout.Token);
        }

        await transaction.CommitAsync();
        await Task.WhenAll(first.WaitUntilListeningAsync(), second.WaitUntilListeningAsync());
        Assert.Equal(1L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
        Assert.Equal(1L, await database.ScalarAsync("SELECT COUNT(*) FROM audit_logs WHERE action = 'USER_CREATED'"));
    }

    [PostgresFact]
    public async Task SeedAuditFailurePreventsStartupAndRollsBackUser()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var setup = new ApplicationProcess(database.ConnectionString))
        {
            await setup.WaitUntilListeningAsync();
        }

        await database.ScalarAsync("ALTER TABLE audit_logs ADD CONSTRAINT reject_seed CHECK (action <> 'USER_CREATED')");
        await using var app = new ApplicationProcess(database.ConnectionString, "Development",
            new Dictionary<string, string>
            {
                ["DevelopmentSeed__RunOnStartup"] = "true",
                ["DevelopmentSeed__AdminEmail"] = "seed@example.com",
                ["DevelopmentSeed__AdminPassword"] = Guid.NewGuid().ToString("N")
            });

        Assert.NotEqual(0, await app.WaitForExitAsync());
        Assert.False(app.HasStartedListening);
        Assert.Equal(0L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
        Assert.Equal(0L, await database.ScalarAsync("SELECT COUNT(*) FROM audit_logs"));
    }

    [Fact]
    public async Task UnreachableDatabasePreventsHttpStartup()
    {
        await using var app = new ApplicationProcess(
            "Host=127.0.0.1;Port=1;Database=missing;Username=unused;Timeout=1;Command Timeout=1");
        Assert.NotEqual(0, await app.WaitForExitAsync());
        Assert.False(app.HasStartedListening);
    }
}
