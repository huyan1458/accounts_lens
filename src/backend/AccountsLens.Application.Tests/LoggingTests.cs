using System.Text.Json;
using System.Text.RegularExpressions;
using AccountsLens.Application.Tests.Support;

namespace AccountsLens.Application.Tests;

public class LoggingTests
{
    [Fact]
    public async Task StartupFailureIsFlushedToReadableConsoleAndHourlyJsonLines()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"accounts-lens-logs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            await using var app = new ApplicationProcess(
                "Host=127.0.0.1;Port=1;Database=missing;Username=unused;Password=logging-secret;Timeout=1",
                environmentOverrides: new Dictionary<string, string>
                {
                    ["Serilog__WriteTo__1__Args__path"] = Path.Combine(directory, "accounts-lens-.jsonl")
                });

            Assert.NotEqual(0, await app.WaitForExitAsync());
            Assert.False(app.HasStartedListening);
            Assert.Contains("Starting AccountsLens.Application", app.Output);
            Assert.Contains("Hosting environment: Production", app.Output);
            Assert.Contains("Initializing database", app.Output);
            Assert.DoesNotContain("Database initialization completed", app.Output);
            Assert.Contains("[FTL]", app.Output);
            Assert.Contains("Application terminated unexpectedly", app.Output);
            Assert.DoesNotContain("logging-secret", app.Output);

            var file = Assert.Single(Directory.GetFiles(directory, "*.jsonl"));
            Assert.Matches(new Regex(@"^accounts-lens-\d{10}\.jsonl$"), Path.GetFileName(file));
            var lines = await File.ReadAllLinesAsync(file);
            Assert.NotEmpty(lines);
            var events = lines.Select(line => JsonDocument.Parse(line)).ToArray();
            try
            {
                var fatal = Assert.Single(events, entry =>
                    entry.RootElement.TryGetProperty("@l", out var level) && level.GetString() == "Fatal");
                Assert.Equal("Application terminated unexpectedly", fatal.RootElement.GetProperty("@mt").GetString());
                Assert.Contains("Npgsql", fatal.RootElement.GetProperty("@x").GetString());
                Assert.DoesNotContain("logging-secret", await File.ReadAllTextAsync(file));
            }
            finally
            {
                foreach (var entry in events)
                {
                    entry.Dispose();
                }
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [PostgresFact]
    public async Task StartupReportsEnvironmentAndActualBoundAddressesWhenFrameworkMessagesAreFiltered()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"accounts-lens-startup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var environment in new[] { "Development", "Staging", "Production" })
            {
                await using var database = await TestDatabase.CreateAsync();
                var logDirectory = Path.Combine(directory, environment);
                await using var app = new ApplicationProcess(database.ConnectionString, environment,
                    new Dictionary<string, string>
                    {
                        ["Serilog__WriteTo__1__Args__path"] = Path.Combine(logDirectory, "accounts-lens-.jsonl"),
                        ["Serilog__MinimumLevel__Override__Microsoft.Hosting.Lifetime"] = "Warning",
                        ["ASPNETCORE_URLS"] = "http://127.0.0.1:0"
                    });
                await app.WaitUntilListeningAsync();
                Assert.Contains($"Hosting environment: {environment}", app.Output);
                Assert.Contains("Database initialization completed", app.Output);

                var file = Assert.Single(Directory.GetFiles(logDirectory, "*.jsonl"));
                var events = await ReadStartupEventsAsync(file);
                try
                {
                    var environmentEvent = Assert.Single(events, entry =>
                        entry.RootElement.GetProperty("@mt").GetString() == "Hosting environment: {EnvironmentName}");
                    Assert.Equal(environment, environmentEvent.RootElement.GetProperty("EnvironmentName").GetString());
                    var listeningEvent = Assert.Single(events, entry =>
                        entry.RootElement.GetProperty("@mt").GetString() == "Now listening on: {Address}");
                    var address = new Uri(listeningEvent.RootElement.GetProperty("Address").GetString()!);
                    Assert.True(address.Port > 0);
                    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                    Assert.Equal("Healthy", await client.GetStringAsync(new Uri(address, "/health/live")));
                    Assert.DoesNotContain(events, entry =>
                        entry.RootElement.TryGetProperty("SourceContext", out var source) &&
                        source.GetString() == "Microsoft.Hosting.Lifetime");
                }
                finally
                {
                    foreach (var entry in events)
                    {
                        entry.Dispose();
                    }
                }
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<JsonDocument[]> ReadStartupEventsAsync(string file)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var contents = await reader.ReadToEndAsync(timeout.Token);
            var events = contents.Split('\n')[..^1]
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => JsonDocument.Parse(line)).ToArray();
            if (events.Any(entry =>
                    entry.RootElement.GetProperty("@mt").GetString() == "Now listening on: {Address}"))
            {
                return events;
            }

            foreach (var entry in events)
            {
                entry.Dispose();
            }

            await Task.Delay(25, timeout.Token);
        }
    }
}
