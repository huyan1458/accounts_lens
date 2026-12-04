using System.Net;
using AccountsLens.Application.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace AccountsLens.Application.Tests;

public class FrontendTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyFrontendNavigationFallsBackToPublishedIndex(bool published)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            if (published)
            {
                await File.WriteAllTextAsync(Path.Combine(root.FullName, "index.html"), "home");
                await File.WriteAllTextAsync(Path.Combine(root.FullName, "main.js"), "script");
            }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { WebRootPath = root.FullName });
            builder.WebHost.UseTestServer();
            await using var app = builder.Build();
            app.UseRouting();
            app.MapGet("/api/example", () => "api");
            app.UseFrontend();
            await app.StartAsync();
            using var client = app.GetTestClient();

            Assert.Equal("api", await client.GetStringAsync("/api/example"));
            foreach (var path in new[] { "/api/missing", "/health/unknown", "/swagger", "/openapi", "/assets/missing", "/missing.js" })
            {
                using var missing = await client.GetAsync(path);
                Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            }

            using var post = await client.PostAsync("/nested/page", null);
            Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
            if (published)
            {
                Assert.Equal("home", await client.GetStringAsync("/"));
                Assert.Equal("home", await client.GetStringAsync("/nested/page"));
                Assert.Equal("script", await client.GetStringAsync("/main.js"));
            }
            else
            {
                using var home = await client.GetAsync("/");
                Assert.Equal(HttpStatusCode.NotFound, home.StatusCode);
            }
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
