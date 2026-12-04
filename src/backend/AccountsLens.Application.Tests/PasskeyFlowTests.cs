using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountsLens.Application.Tests.Support;
using StackExchange.Redis;

namespace AccountsLens.Application.Tests;

public class PasskeyFlowTests
{
    private const string Root = "/api/v1/auth/passkeys";
    private const string Origin = "https://accounts.example.test";

    [PostgresFact]
    public async Task RegistrationRequiresPasswordAndChallengesAreScopedAndConsumedOnce()
    {
        await using var database = await TestDatabase.CreateAsync();
        var prefix = $"passkey-test:{Guid.NewGuid():N}:";
        var settings = new Dictionary<string, string>
        {
            ["Passkeys__Origin"] = Origin,
            ["Auth__TrustedOrigins__0"] = Origin,
            ["Redis__KeyPrefix"] = prefix,
            ["DevelopmentSeed__RunOnStartup"] = "true",
            ["DevelopmentSeed__AdminEmail"] = AuthTestHost.Email,
            ["DevelopmentSeed__AdminPassword"] = AuthTestHost.Password,
            ["Vault__ActiveKeyId"] = "test",
            ["Vault__Keys__test"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
        };
        await using var app = new ApplicationProcess(database.ConnectionString, "Development", settings);
        await app.WaitUntilListeningAsync();
        using var redis = await ConnectionMultiplexer.ConnectAsync(
            Environment.GetEnvironmentVariable("ACCOUNTS_LENS_TEST_REDIS") ?? "localhost:6379");
        var cache = redis.GetDatabase();

        async Task<HttpResponseMessage> Post(string path, object body, HttpStatusCode status,
            string? cookie = null, string origin = Origin)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
            request.Headers.Add("Origin", origin);
            if (cookie != null) request.Headers.Add("Cookie", cookie);
            var response = await app.Client.SendAsync(request);
            Assert.Equal(status, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            return response;
        }

        async Task<string> Login()
        {
            using var response = await Post("/api/v1/auth/login",
                new { email = AuthTestHost.Email, password = AuthTestHost.Password }, HttpStatusCode.OK);
            return response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        }

        var owner = await Login();
        var otherSession = await Login();
        var register = new { name = "Laptop", password = AuthTestHost.Password };
        await Post(Root + "/register/options", register, HttpStatusCode.Unauthorized);
        await Post(Root + "/register/options", new { name = "Laptop", password = "incorrect" },
            HttpStatusCode.Forbidden, owner);
        await Post(Root + "/login/options", new { }, HttpStatusCode.Forbidden, origin:
            app.Client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        using var options = await Post(Root + "/register/options", register, HttpStatusCode.OK, owner);
        var data = (await options.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        var selection = data.GetProperty("publicKey").GetProperty("authenticatorSelection");
        Assert.Equal("required", selection.GetProperty("residentKey").GetString());
        Assert.Equal("required", selection.GetProperty("userVerification").GetString());
        var flowId = data.GetProperty("flowId").GetGuid();
        var key = Assert.Single(redis.GetServer(redis.GetEndPoints().First())
            .Keys(pattern: prefix + $"passkey:Register:{flowId:N}:*"));
        Assert.InRange((await cache.KeyTimeToLiveAsync(key))!.Value, TimeSpan.Zero, TimeSpan.FromMinutes(5));
        var incomplete = new { flowId, credential = new { } };
        await Post(Root + "/register/finish", incomplete, HttpStatusCode.Forbidden, otherSession);
        await Post(Root + "/login/finish", incomplete, HttpStatusCode.Unauthorized);
        Assert.True(await cache.KeyExistsAsync(key));
        await Post(Root + "/register/finish", incomplete, HttpStatusCode.Forbidden, owner);
        Assert.False(await cache.KeyExistsAsync(key));
        await Post(Root + "/register/finish", incomplete, HttpStatusCode.Forbidden, owner);

        for (var i = 0; i < 5; i++)
            await Post(Root + "/unlock/finish", incomplete, HttpStatusCode.Forbidden, owner);
        await Post("/api/v1/accounts/unlock", new { password = AuthTestHost.Password },
            HttpStatusCode.TooManyRequests, otherSession);
    }
}
