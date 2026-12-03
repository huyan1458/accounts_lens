using System.Net;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using AccountsLens.Application.Extensions;
using AccountsLens.Application.HealthChecks;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Tests.Support;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AccountsLens.Application.Tests;

public class DatabaseHealthTests
{
    [PostgresFact]
    public async Task DatabaseOutageFailsReadinessButNotProcessLiveness()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new ApplicationProcess(database.ConnectionString);
        await app.WaitUntilListeningAsync();
        Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync("/health")).StatusCode);
        await database.DropAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await app.Client.GetAsync("/health/ready")).StatusCode);
        using var alias = await app.Client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, alias.StatusCode);
        Assert.Equal("Unhealthy", await alias.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync("/health/live")).StatusCode);
    }

    [PostgresFact]
    public async Task InvalidHealthCheckTimeoutPreventsStartup()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new ApplicationProcess(database.ConnectionString,
            environmentOverrides: new Dictionary<string, string> { ["HealthChecks__TimeoutSeconds"] = "0" });
        Assert.NotEqual(0, await app.WaitForExitAsync());
        Assert.False(app.HasStartedListening);
    }

    [PostgresFact]
    public async Task StalledDatabaseProbeReturns503ByTheDeadlineAndKeepsItsScopeUntilCleanup()
    {
        await using var database = await TestDatabase.CreateAsync();
        var stalledConnection = new StalledConnectionInterceptor();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = database.ConnectionString,
            ["HealthChecks:TimeoutSeconds"] = "1",
            ["Database:MaxRetryCount"] = "0"
        });
        builder.Services.AddPersistence(builder.Configuration, builder.Environment);
        builder.Services.AddOptions<HealthChecksOptions>()
            .Bind(builder.Configuration.GetSection(HealthChecksOptions.SectionName));
        builder.Services.AddHealthChecks()
            .AddCheck<PostgresReadinessHealthCheck>("postgres", tags: ["ready"]);
        builder.Services.AddDbContext<AccountsLensDbContext>(options => options.AddInterceptors(stalledConnection));
        await using var app = builder.Build();
        app.MapApplicationHealthChecks();
        await app.StartAsync();
        // Exercise provider cleanup separately from cold EF model initialization.
        await using (var warmup = app.Services.CreateAsyncScope())
        {
            var context = warmup.ServiceProvider.GetRequiredService<AccountsLensDbContext>();
            _ = context.Database.GetDbConnection();
            _ = context.Model;
        }
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var stopwatch = Stopwatch.StartNew();
        var request = client.GetAsync("/health/ready");
        try
        {
            await stalledConnection.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var response = await request.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(3));
            Assert.False(stalledConnection.Finished.Task.IsCompleted);
        }
        finally
        {
            stalledConnection.Release.TrySetResult();
            if (stalledConnection.Started.Task.IsCompletedSuccessfully)
            {
                await stalledConnection.Finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            await request;
        }

        Assert.True(stalledConnection.ConnectionWasOpenAfterRelease);
    }

    private sealed class StalledConnectionInterceptor : DbConnectionInterceptor
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool ConnectionWasOpenAfterRelease { get; private set; }

        public override async Task ConnectionOpenedAsync(DbConnection connection,
            ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            // Model a provider operation whose cancellation cleanup does not finish immediately.
            await Release.Task;
            ConnectionWasOpenAfterRelease = connection.State == ConnectionState.Open;
            Finished.TrySetResult();
        }
    }
}
