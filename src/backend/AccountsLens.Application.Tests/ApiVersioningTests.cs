using System.Net;
using System.Text.Json;
using AccountsLens.Application.Extensions;
using AccountsLens.Application.HealthChecks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AccountsLens.Application.Tests;

public class ApiVersioningTests
{
    [Theory]
    [InlineData("/api/v1/widgets", "v1")]
    [InlineData("/api/v1.0/widgets", "v1")]
    [InlineData("/api/v2/widgets", "v2")]
    public async Task UrlVersionSelectsItsOwnEndpoint(string path, string expected)
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expected, await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.TryGetValues("api-supported-versions", out var supportedVersions));
        Assert.Contains(expected == "v1" ? "1.0" : "2.0",
            supportedVersions.SelectMany(value => value.Split(", ")));
    }

    [Theory]
    [InlineData("/api/widgets")]
    [InlineData("/api/widgets?api-version=1.0")]
    [InlineData("/api/v3/widgets")]
    [InlineData("/api/vinvalid/widgets")]
    [InlineData("/v1/widgets")]
    [InlineData("/widgets")]
    public async Task MissingUnsupportedOrMalformedVersionDoesNotReachBusinessEndpoints(string path)
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/widgets?api-version=2.0", HttpStatusCode.OK, "v1")]
    [InlineData("/api/v3/widgets?api-version=1.0", HttpStatusCode.NotFound, "")]
    public async Task QueryAndHeaderVersionsCannotOverrideUrlVersion(string path, HttpStatusCode status,
        string expected)
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("api-version", "2.0");

        using var response = await client.SendAsync(request);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/openapi/v1.json", "1.0", "/api/v1/widgets", "/api/v2/widgets")]
    [InlineData("/openapi/v2.json", "2.0", "/api/v2/widgets", "/api/v1/widgets")]
    [InlineData("/swagger/v1/swagger.json", "1.0", "/api/v1/widgets", "/api/v2/widgets")]
    [InlineData("/swagger/v2/swagger.json", "2.0", "/api/v2/widgets", "/api/v1/widgets")]
    public async Task DevelopmentDocumentsContainOnlyTheirOwnVersion(string path, string version,
        string includedPath, string excludedPath)
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(version, document.RootElement.GetProperty("info").GetProperty("version").GetString());
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty(includedPath, out _));
        Assert.False(paths.TryGetProperty(excludedPath, out _));
        Assert.DoesNotContain(paths.EnumerateObject(), property => property.Name.Contains('{'));
        Assert.DoesNotContain(paths.EnumerateObject(), property => property.Name.StartsWith("/health"));
    }

    [Fact]
    public async Task SwaggerListsEveryRegisteredVersion()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var html = await client.GetStringAsync("/swagger/index.html");
        var script = await client.GetStringAsync("/swagger/index.js");

        Assert.Contains("index.js", html);
        Assert.Contains("v1/swagger.json", script);
        Assert.Contains("v2/swagger.json", script);
        Assert.Contains("Accounts Lens API v1", script);
        Assert.Contains("Accounts Lens API v2", script);
    }

    [Theory]
    [InlineData("Staging", "/swagger")]
    [InlineData("Staging", "/swagger/index.html")]
    [InlineData("Staging", "/swagger/v1/swagger.json")]
    [InlineData("Staging", "/openapi/v1.json")]
    [InlineData("Production", "/swagger")]
    [InlineData("Production", "/swagger/index.html")]
    [InlineData("Production", "/swagger/v1/swagger.json")]
    [InlineData("Production", "/openapi/v1.json")]
    public async Task ApiDocumentationIsUnavailableOutsideDevelopment(string environment, string path)
    {
        await using var app = await CreateApplicationAsync(environment);
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("v1", await client.GetStringAsync("/api/v1/widgets"));
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task InitialV1DocumentIsAvailableBeforeBusinessEndpointsAreAdded(string path)
    {
        await using var app = await CreateApplicationAsync(mapBusinessEndpoints: false);
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Empty(document.RootElement.GetProperty("paths").EnumerateObject());
    }

    [Fact]
    public async Task LivenessRemainsAvailableWithoutAnApiVersion()
    {
        await using var app = await CreateApplicationAsync("Production");
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        Assert.False(response.Headers.Contains("api-supported-versions"));
    }

    private static async Task<WebApplication> CreateApplicationAsync(string environment = "Development",
        bool mapBusinessEndpoints = true)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
            ApplicationName = typeof(ApiEndpointExtensions).Assembly.GetName().Name
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddApplicationApiVersioning();
        builder.Services.AddApplicationHealthChecks(new ConfigurationBuilder().Build());
        var app = builder.Build();
        var api = app.MapGroup("/api");
        var v1 = api.MapApiVersion(1);
        if (mapBusinessEndpoints)
        {
            v1.MapGet("/widgets", () => "v1");
            api.MapApiVersion(2).MapGet("/widgets", () => "v2");
        }

        app.MapApplicationHealthChecks();
        app.MapApplicationApiDocumentation();
        try
        {
            await app.StartAsync();
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }
}
