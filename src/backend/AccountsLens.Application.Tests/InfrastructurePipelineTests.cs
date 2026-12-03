using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AccountsLens.Application.Tests.Support;

namespace AccountsLens.Application.Tests;

public class InfrastructurePipelineTests
{
    [PostgresFact]
    public async Task ProductionProcessAppliesValidationAndTrustedClientLimitsWithRealDependencies()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new ApplicationProcess(database.ConnectionString, environmentOverrides:
            new Dictionary<string, string>
            {
                ["Auth__TrustedOrigins__0"] = "https://portal.example",
                ["ReverseProxy__Enabled"] = "true",
                ["ReverseProxy__KnownProxies__0"] = "127.0.0.1",
                ["RateLimit__LoginPermitLimit"] = "2"
            });
        await app.WaitUntilListeningAsync();
        app.Client.DefaultRequestHeaders.Add("Origin", "https://portal.example");
        app.Client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        using var health = await app.Client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        app.Client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.1");
        using var invalid = await app.Client.PostAsJsonAsync("/api/v1/auth/login",
            new { email = "invalid", password = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var body = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.Equal("INVALID_REQUEST", body.RootElement.GetProperty("code").GetString());
        Assert.NotEmpty(body.RootElement.GetProperty("details").GetProperty("errors")
            .GetProperty("email").EnumerateArray());

        using var wrong = await LoginAsync(app.Client);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        using var rejected = await LoginAsync(app.Client);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);

        app.Client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        app.Client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.2");
        using var otherClient = await LoginAsync(app.Client);
        Assert.Equal(HttpStatusCode.Unauthorized, otherClient.StatusCode);
        app.Client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        app.Client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.3");
        using var malformed = await app.Client.PostAsync("/api/v1/auth/login",
            new StringContent("{bad-json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using var malformedBody = JsonDocument.Parse(await malformed.Content.ReadAsStringAsync());
        Assert.Equal("INVALID_REQUEST", malformedBody.RootElement.GetProperty("code").GetString());
        using var swagger = await app.Client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.NotFound, swagger.StatusCode);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@example.com", password = "wrong-password" });
}
