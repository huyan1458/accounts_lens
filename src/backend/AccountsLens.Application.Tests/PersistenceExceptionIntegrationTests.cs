using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using AccountsLens.Application.Api;
using AccountsLens.Application.Tests.Support;

namespace AccountsLens.Application.Tests;

public class PersistenceExceptionIntegrationTests
{
    [PostgresFact]
    public async Task ActualPostgresUniqueAndForeignKeyFailuresUseSafeConflictEnvelopes()
    {
        await using var database = await TestDatabase.CreateAsync();
        var options = new DbContextOptionsBuilder<ConstraintProbeContext>()
            .UseNpgsql(database.ConnectionString).Options;
        await using var db = new ConstraintProbeContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Add(new ConstraintProbe { Id = 1, Value = "private@example.com" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        db.Add(new ConstraintProbe { Id = 2, Value = "private@example.com" });
        await AssertConflictAsync(db, "DATA_CONFLICT");
        db.ChangeTracker.Clear();

        db.Add(new ConstraintProbe { Id = 3, Value = "another-private-value", ParentId = 999 });
        await AssertConflictAsync(db, "REFERENCE_CONFLICT");
    }

    private static async Task AssertConflictAsync(DbContext db, string code)
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        var middleware = new ApiExceptionMiddleware(async _ => { await db.SaveChangesAsync(); },
            NullLogger<ApiExceptionMiddleware>.Instance);
        await middleware.InvokeAsync(context);

        Assert.Equal(409, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("private", body.RootElement.GetRawText());
        Assert.DoesNotContain("constraint_probe", body.RootElement.GetRawText());
    }

    private sealed class ConstraintProbeContext(DbContextOptions<ConstraintProbeContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<ConstraintProbe>();
            entity.ToTable("constraint_probe");
            entity.HasKey(probe => probe.Id);
            entity.HasIndex(probe => probe.Value).IsUnique();
            entity.HasOne<ConstraintProbe>().WithMany().HasForeignKey(probe => probe.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    private sealed class ConstraintProbe
    {
        public int Id { get; set; }
        public required string Value { get; set; }
        public int? ParentId { get; set; }
    }
}
