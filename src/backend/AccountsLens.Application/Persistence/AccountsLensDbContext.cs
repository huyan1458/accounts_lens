using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AccountsLens.Application.Persistence;

public class AccountsLensDbContext(DbContextOptions<AccountsLensDbContext> options) : DbContext(options)
{
    internal bool Saving { get; private set; }

    private void BeginSave()
    {
        if (ExecutionStrategy.Current is not null &&
            Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Do not wrap standalone saves in a retry strategy.");
        }

        Saving = true;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BeginSave();
        try { return base.SaveChanges(acceptAllChangesOnSuccess); }
        finally { Saving = false; }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        BeginSave();
        try { return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
        finally { Saving = false; }
    }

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