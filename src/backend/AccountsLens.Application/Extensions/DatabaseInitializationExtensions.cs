using AccountsLens.Application.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AccountsLens.Application.Extensions;

public static class DatabaseInitializationExtensions
{
    public static async Task InitializeDatabaseAsync(this WebApplication app,
        CancellationToken cancellationToken = default)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
        // Migrations hold a database session lock. Ending this connection also releases it on failure.
        var connection = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString())
        {
            Pooling = false,
            Multiplexing = false
        };
        context.Database.SetConnectionString(connection.ConnectionString);
        await context.Database.MigrateAsync(cancellationToken);
    }
}
