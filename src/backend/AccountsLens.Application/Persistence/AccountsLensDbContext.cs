using Microsoft.EntityFrameworkCore;

namespace AccountsLens.Application.Persistence;

public class AccountsLensDbContext(DbContextOptions<AccountsLensDbContext> options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<DateTimeOffset>()
            .HaveColumnType("timestamp with time zone");
        configurationBuilder.Properties<DateOnly>().HaveColumnType("date");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AccountsLensDbContext).Assembly);
    }
}