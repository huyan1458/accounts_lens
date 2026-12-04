using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Tests.Support;
using AccountsLens.Contracts.Auth;
using AccountsLens.Contracts.Vault;
using Microsoft.AspNetCore.TestHost;
using Npgsql;

namespace AccountsLens.Application.Tests;

public class LoginTotpFlowTests
{
    private const string Auth = "/api/v1/auth";
    private const string Password = AuthTestHost.Password;
    private static readonly object Credentials = new { email = AuthTestHost.Email, password = Password };

    [Fact]
    public async Task BindingRequiresTheSameSessionAndLoginRequiresAnUnusedValidCode()
    {
        var clock = new TestClock();
        await using var app = await AuthTestHost.CreateAsync(Settings(), clock: clock);
        using var client = app.GetTestClient();
        var owner = await SignInAsync(client);
        var otherSession = await SignInAsync(client);
        var setup = await StartAsync(client, owner);
        Assert.Contains("otpauth://totp/Accounts%20Lens:", setup.OtpauthUri);
        Assert.Contains($"secret={setup.Secret}", setup.OtpauthUri);
        var code = Code(setup, clock.GetUtcNow());

        using var other = await PostAsync(client, "/totp/enable", new { setup.SetupId, code }, otherSession);
        await ExpectErrorAsync(other, HttpStatusCode.Conflict, "TOTP_FLOW_INVALID");
        using var rejectedOrigin = await PostAsync(client, "/totp/enable", new { setup.SetupId, code }, owner,
            origin: "https://untrusted.example");
        await ExpectErrorAsync(rejectedOrigin, HttpStatusCode.Forbidden, "INVALID_ORIGIN");
        await EnableAsync(client, owner, setup, clock.GetUtcNow());

        var first = await ChallengeAsync(client);
        var second = await ChallengeAsync(client);
        using var invalid = await VerifyAsync(client, first, code);
        await ExpectErrorAsync(invalid, HttpStatusCode.Forbidden, "INVALID_TOTP_CODE");
        using var anonymous = await client.GetAsync(Auth + "/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        clock.Advance(TimeSpan.FromSeconds(30));
        code = Code(setup, clock.GetUtcNow());
        using var success = await VerifyAsync(client, first, code);
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        Assert.StartsWith(AuthTestHost.CookieName, Cookie(success));
        Assert.Equal(AuthTestHost.Email, (await DataAsync<CurrentUserResponse>(success)).Email);

        using var replay = await VerifyAsync(client, first, code);
        await ExpectErrorAsync(replay, HttpStatusCode.Conflict, "TOTP_FLOW_INVALID");
        using var crossChallengeReplay = await VerifyAsync(client, second, code);
        await ExpectErrorAsync(crossChallengeReplay, HttpStatusCode.Forbidden, "INVALID_TOTP_CODE");

        clock.Advance(TimeSpan.FromSeconds(30));
        using var disabled = await PostAsync(client, "/totp/disable",
            new { currentPassword = Password, code = Code(setup, clock.GetUtcNow()) }, owner);
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        Assert.False((await DataAsync<LoginTotpStatus>(disabled)).Enabled);
        using var invalidated = await VerifyAsync(client, second, Code(setup, clock.GetUtcNow()));
        await ExpectErrorAsync(invalidated, HttpStatusCode.Conflict, "TOTP_FLOW_INVALID");
        await SignInAsync(client);
    }

    [Fact]
    public async Task ExpiredAndPrePasswordChangeChallengesCannotSignIn()
    {
        var clock = new TestClock();
        await using var app = await AuthTestHost.CreateAsync(Settings(), clock: clock);
        using var client = app.GetTestClient();
        var owner = await SignInAsync(client);
        var abandoned = await StartAsync(client, owner);
        clock.Advance(TimeSpan.FromMinutes(6));
        using var oldSetup = await PostAsync(client, "/totp/enable",
            new { abandoned.SetupId, code = Code(abandoned, clock.GetUtcNow()) }, owner);
        await ExpectErrorAsync(oldSetup, HttpStatusCode.Conflict, "TOTP_FLOW_INVALID");

        var setup = await StartAsync(client, owner);
        await EnableAsync(client, owner, setup, clock.GetUtcNow());
        var expired = await ChallengeAsync(client);
        clock.Advance(TimeSpan.FromMinutes(6));
        using var stale = await VerifyAsync(client, expired, Code(setup, clock.GetUtcNow()));
        await ExpectErrorAsync(stale, HttpStatusCode.Conflict, "TOTP_FLOW_INVALID");

        var oldPassword = await ChallengeAsync(client);
        const string replacement = "Different password 1!";
        using var changed = await PostAsync(client, "/password", new
        {
            currentPassword = Password,
            newPassword = replacement,
            confirmNewPassword = replacement
        }, owner);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        using var invalidated = await VerifyAsync(client, oldPassword, Code(setup, clock.GetUtcNow()));
        await ExpectErrorAsync(invalidated, HttpStatusCode.Conflict, "TOTP_FLOW_INVALID");
        using var fresh = await PostAsync(client, "/login",
            new { email = AuthTestHost.Email, password = replacement });
        Assert.Equal(HttpStatusCode.Accepted, fresh.StatusCode);
        Assert.False(fresh.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task ReissuingAChallengeDoesNotResetTheUsersAttemptLimit()
    {
        var clock = new TestClock();
        await using var app = await AuthTestHost.CreateAsync(Settings(), clock: clock);
        using var client = app.GetTestClient();
        var setupOwner = await SignInAsync(client);
        var setup = await StartAsync(client, setupOwner);
        await EnableAsync(client, setupOwner, setup, clock.GetUtcNow());
        var consumedCode = Code(setup, clock.GetUtcNow());
        var challenge = await ChallengeAsync(client);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var denied = await VerifyAsync(client, challenge, consumedCode);
            await ExpectErrorAsync(denied, HttpStatusCode.Forbidden, "INVALID_TOTP_CODE");
        }

        var nextChallenge = await ChallengeAsync(client);
        clock.Advance(TimeSpan.FromSeconds(30));
        using var limited = await VerifyAsync(client, nextChallenge, Code(setup, clock.GetUtcNow()));
        await ExpectErrorAsync(limited, HttpStatusCode.TooManyRequests, "RATE_LIMIT_EXCEEDED");
        Assert.Equal(TimeSpan.FromMinutes(1), limited.Headers.RetryAfter?.Delta);
    }

    [PostgresFact]
    public async Task TwoApiInstancesCannotConsumeTheSameTimeStepAndPersistOnlyEncryptedSeed()
    {
        await using var database = await TestDatabase.CreateAsync();
        var settings = Settings().ToDictionary(pair => pair.Key.Replace(":", "__"), pair => pair.Value!);
        settings["DevelopmentSeed__RunOnStartup"] = "true";
        settings["DevelopmentSeed__AdminEmail"] = AuthTestHost.Email;
        settings["DevelopmentSeed__AdminPassword"] = Password;
        settings["Redis__KeyPrefix"] = $"login-totp-test:{Guid.NewGuid():N}:";
        await using var first = new ApplicationProcess(database.ConnectionString, "Development", settings);
        await first.WaitUntilListeningAsync();
        await using var second = new ApplicationProcess(database.ConnectionString, "Development", settings);
        await second.WaitUntilListeningAsync();

        var owner = await SignInAsync(first.Client);
        var setup = await StartAsync(first.Client, owner);
        var now = DateTimeOffset.UtcNow;
        if (now.ToUnixTimeSeconds() % 30 >= 27)
            await Task.Delay(TimeSpan.FromSeconds(4));
        await EnableAsync(first.Client, owner, setup, DateTimeOffset.UtcNow.AddSeconds(-30));

        var firstChallenge = await ChallengeAsync(first.Client);
        var secondChallenge = await ChallengeAsync(second.Client);
        var code = Code(setup, DateTimeOffset.UtcNow);
        var results = await Task.WhenAll(VerifyAsync(first.Client, firstChallenge, code),
            VerifyAsync(second.Client, secondChallenge, code));
        using var accepted = Assert.Single(results, result => result.StatusCode == HttpStatusCode.OK);
        using var rejected = Assert.Single(results, result => result.StatusCode != HttpStatusCode.OK);
        Assert.Contains(rejected.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.Conflict });
        Assert.True(accepted.Headers.Contains("Set-Cookie"));
        Assert.False(rejected.Headers.Contains("Set-Cookie"));

        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var stored = new NpgsqlCommand(
            "select octet_length(login_totp_ciphertext) from users where login_totp_binding_id = @id", connection);
        stored.Parameters.AddWithValue("id", setup.SetupId);
        Assert.Equal(48, await stored.ExecuteScalarAsync());

        await using var logins = new NpgsqlCommand(
            "select count(*) from security_events where event_type = 'LOGIN_SUCCEEDED'", connection);
        Assert.Equal(2L, await logins.ExecuteScalarAsync());

        settings["Vault__Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        await using var differentKey = new ApplicationProcess(database.ConnectionString, "Development", settings);
        await differentKey.WaitUntilListeningAsync();
        var unavailable = await ChallengeAsync(differentKey.Client);
        using var denied = await VerifyAsync(differentKey.Client, unavailable, code);
        await ExpectErrorAsync(denied, HttpStatusCode.ServiceUnavailable, "LOGIN_TOTP_UNAVAILABLE");
    }

    private static Dictionary<string, string?> Settings() => new()
    {
        ["Vault:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Auth:TrustedOrigins:0"] = AuthTestHost.TrustedOrigin,
        ["RateLimit:LoginPermitLimit"] = "20"
    };

    private static async Task<string> SignInAsync(HttpClient client)
    {
        using var response = await PostAsync(client, "/login", Credentials);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Cookie(response);
    }

    private static async Task<Guid> ChallengeAsync(HttpClient client)
    {
        using var response = await PostAsync(client, "/login", Credentials);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.False(response.Headers.Contains("Idempotency-Replayed"));
        return (await DataAsync<LoginTotpChallenge>(response)).ChallengeId;
    }

    private static async Task<LoginTotpSetup> StartAsync(HttpClient client, string cookie)
    {
        using var response = await PostAsync(client, "/totp/setup", new { currentPassword = Password }, cookie);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await DataAsync<LoginTotpSetup>(response);
    }

    private static async Task EnableAsync(HttpClient client, string cookie, LoginTotpSetup setup, DateTimeOffset now)
    {
        using var response = await PostAsync(client, "/totp/enable", new { setup.SetupId, code = Code(setup, now) }, cookie);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await DataAsync<LoginTotpStatus>(response)).Enabled);
    }

    private static Task<HttpResponseMessage> VerifyAsync(HttpClient client, Guid challengeId, string code) =>
        PostAsync(client, "/login/totp", new { challengeId, code });

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body,
        string? cookie = null, string origin = AuthTestHost.TrustedOrigin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Auth + path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Idempotency-Key", "same-client-key");
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        var result = await client.SendAsync(request);
        Assert.True(result.Headers.CacheControl?.NoStore);
        return result;
    }

    private static async Task ExpectErrorAsync(HttpResponseMessage response, HttpStatusCode status, string error)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Equal(error, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    private static async Task<T> DataAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data")
            .Deserialize<T>(AccountsLens.Contracts.ContractJson.Options)!;

    private static string Cookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

    private static string Code(LoginTotpSetup setup, DateTimeOffset now) =>
        VaultTotp.Generate(new TotpCredential(setup.Secret, TotpAlgorithm.Sha1, 6, 30), now).Code;

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.Parse("2026-12-04T10:05:10Z");
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan amount) => _now += amount;
    }
}
