using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Application.Tests.Support;
using AccountsLens.Contracts;
using AccountsLens.Contracts.Auth;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AccountsLens.Application.Tests;

public class ProfileFlowTests
{
    private const string Path = "/api/v1/auth/profile";

    [Fact]
    public async Task ProfileRequiresSessionAndDisablesCaching()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var response = await app.GetTestClient().GetAsync(Path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("192.0.2.10", "198.51.100.7", "198.51.100.0/24")]
    [InlineData("192.0.2.10", "2001:db8:abcd:12:34::56", "2001:db8:abcd:12::/64")]
    [InlineData("::ffff:203.0.113.5", "198.51.100.7", "203.0.113.0/24")]
    public async Task PasswordLoginRecordsOnlyTheNetworkOfTheResolvedClient(
        string connectionIp, string forwardedFor, string expectedNetwork)
    {
        await using var app = await AuthTestHost.CreateAsync(new Dictionary<string, string?>
        {
            ["ReverseProxy:Enabled"] = "true",
            ["ReverseProxy:KnownProxies:0"] = "192.0.2.10"
        });
        using var client = new HttpClient(app.GetTestServer().CreateHandler(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(connectionIp);
        })) { BaseAddress = new Uri("http://api.example") };
        client.DefaultRequestHeaders.Add("Origin", AuthTestHost.TrustedOrigin);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        await SignInAsync(client);

        using var response = await client.GetAsync(Path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var profile = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(AuthTestHost.Email, profile.GetProperty("email").GetString());
        Assert.Equal("管理员", profile.GetProperty("displayName").GetString());
        Assert.Equal("platformAdmin", profile.GetProperty("role").GetString());
        Assert.True(profile.GetProperty("createdAt").TryGetDateTimeOffset(out _));
        Assert.False(profile.TryGetProperty("passwordHash", out _));
        var login = Assert.Single(profile.GetProperty("recentLogins").EnumerateArray());
        Assert.Equal("password", login.GetProperty("method").GetString());
        Assert.Equal(expectedNetwork, login.GetProperty("sourceNetwork").GetString());
        Assert.True(login.GetProperty("occurredAt").TryGetDateTimeOffset(out _));
    }

    [Fact]
    public async Task ProfileReturnsOnlyTheTenLatestSuccessfulLoginsForTheSessionOwner()
    {
        await using var app = await AuthTestHost.CreateAsync();
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Origin", AuthTestHost.TrustedOrigin);
        await SignInAsync(client);

        var otherUserId = Guid.NewGuid();
        var latestFixtureTime = DateTimeOffset.UtcNow.AddHours(-1);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IRepository<UserEntity, Guid>>();
            var owner = Assert.Single(await users.ListAsync());
            await users.AddAsync(new UserEntity
            {
                Id = otherUserId,
                Email = "other@example.test",
                DisplayName = "另一位用户",
                Role = UserRole.PlatformAdmin,
                CreatedAt = owner.CreatedAt,
                UpdatedAt = owner.UpdatedAt
            });

            var events = scope.ServiceProvider.GetRequiredService<IRepository<SecurityEventEntity, Guid>>();
            for (var index = 0; index < 11; index++)
            {
                await events.AddAsync(new SecurityEventEntity
                {
                    ActorUserId = owner.Id,
                    EventType = "LOGIN_SUCCEEDED",
                    Result = "SUCCESS",
                    OccurredAt = latestFixtureTime.AddDays(-index),
                    Details = "internal audit details"
                });
            }

            await events.AddAsync(new SecurityEventEntity
            {
                Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
                ActorUserId = owner.Id,
                EventType = "LOGIN_SUCCEEDED",
                Result = "SUCCESS",
                OccurredAt = latestFixtureTime,
                LoginMethod = LoginMethod.Passkey,
                SourceNetwork = "198.51.100.0/24"
            });

            foreach (var (userId, type, result) in new[]
            {
                (otherUserId, "LOGIN_SUCCEEDED", "SUCCESS"),
                (owner.Id, "LOGIN_FAILED", "DENIED"),
                (owner.Id, "LOGOUT", "SUCCESS"),
                (owner.Id, "LOGIN_SUCCEEDED", "FAILURE")
            })
            {
                await events.AddAsync(new SecurityEventEntity
                {
                    ActorUserId = userId,
                    EventType = type,
                    Result = result,
                    OccurredAt = latestFixtureTime.AddMinutes(5)
                });
            }

            await events.SaveChangesAsync();
        }

        using var response = await client.GetAsync($"{Path}?userId={otherUserId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(AuthTestHost.Email, profile.GetProperty("email").GetString());
        var logins = profile.GetProperty("recentLogins").EnumerateArray().ToArray();
        Assert.Equal(10, logins.Length);
        Assert.Equal("password", logins[0].GetProperty("method").GetString());
        Assert.Equal("passkey", logins[1].GetProperty("method").GetString());
        Assert.Equal(latestFixtureTime, logins[1].GetProperty("occurredAt").GetDateTimeOffset());
        Assert.Equal(latestFixtureTime, logins[2].GetProperty("occurredAt").GetDateTimeOffset());
        Assert.False(logins[2].TryGetProperty("method", out _));
        Assert.False(logins[2].TryGetProperty("sourceNetwork", out _));
        Assert.False(logins[2].TryGetProperty("details", out _));
        Assert.Equal(latestFixtureTime.AddDays(-7), logins[^1].GetProperty("occurredAt").GetDateTimeOffset());
    }

    private static async Task SignInAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(AuthTestHost.Email, AuthTestHost.Password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        client.DefaultRequestHeaders.Add("Cookie", response.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
    }
}
