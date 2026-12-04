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
        try
        {
            await context.Database.MigrateAsync(cancellationToken);
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.DuplicateTable)
        {
            // 其他实例可能在两次迁移之间完成了剩余迁移。以独立连接读取已提交的历史。
            await using var check = app.Services.CreateAsyncScope();
            var persisted = check.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
            var pending = await persisted.Database.GetPendingMigrationsAsync(cancellationToken);
            if (pending.Any())
            {
                throw;
            }

            app.Logger.LogInformation("All migrations were already applied during concurrent startup");
        }
    }
}
