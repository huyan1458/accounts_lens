using AccountsLens.Application.Tests.Support;

namespace AccountsLens.Application.Tests;

public class DatabaseStartupTests
{
    [PostgresFact]
    public async Task StartupInitializesMigrationHistoryBeforeListeningAndCanRepeat()
    {
        foreach (var environment in new[] { "Development", "Staging", "Production" })
        {
            await using var database = await TestDatabase.CreateAsync();
            for (var attempt = 0; attempt < 2; attempt++)
            {
                await using var app = new ApplicationProcess(database.ConnectionString, environment);
                await app.WaitUntilListeningAsync();
                Assert.Equal(true, await database.ScalarAsync(
                    "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = '__EFMigrationsHistory')"));
                Assert.Equal(1L, await database.ScalarAsync("SELECT COUNT(*) FROM \"__EFMigrationsHistory\""));
                Assert.Equal(0L, await database.ScalarAsync("SELECT COUNT(*) FROM users"));
            }
        }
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
