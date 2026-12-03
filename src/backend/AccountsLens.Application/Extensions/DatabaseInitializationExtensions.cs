using AccountsLens.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AccountsLens.Application.Extensions;

public static class DatabaseInitializationExtensions
{
    public static async Task InitializeDatabaseAsync(this WebApplication app,
        CancellationToken cancellationToken = default)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }
}