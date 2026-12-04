using System.Security.Cryptography;
using System.Text;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Events;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Contracts.Auth;
using Microsoft.EntityFrameworkCore;

namespace AccountsLens.Application.Services;

internal sealed class LoginTotpService(
    IRepository<UserEntity, Guid> users,
    ICacheRepository cache,
    ICurrentUser current,
    VaultCryptography cryptography,
    IEventService events,
    TimeProvider clock)
{
    private static readonly TimeSpan FlowLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan AttemptWindow = TimeSpan.FromMinutes(1);

    public async Task<LoginTotpStatus> StatusAsync(CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        return new LoginTotpStatus(user.LoginTotpBindingId.HasValue);
    }

    public async Task<LoginTotpSetup> StartAsync(StartTotpSetupRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        await CheckAttemptsAsync("setup", user.Id);
        RequirePassword(user, request.CurrentPassword);
        if (user.LoginTotpBindingId.HasValue)
            throw new LoginTotpException(LoginTotpFailure.AlreadyEnabled);

        var id = Guid.NewGuid();
        var key = RandomNumberGenerator.GetBytes(LoginTotp.SecretBytes);
        try
        {
            if (!cryptography.Available)
                throw new LoginTotpException(LoginTotpFailure.Unavailable);

            var ciphertext = cryptography.Protect(key, SecretContext(user.Id, id));
            var setup = new SetupFlow(ciphertext, PasswordStamp(user), clock.GetUtcNow() + FlowLifetime);
            await cache.SetAsync(SetupKey(user.Id, id), setup, FlowLifetime);
            var secret = LoginTotp.EncodeSecret(key);
            var label = Uri.EscapeDataString(user.Email);
            return new LoginTotpSetup(id, secret,
                $"otpauth://totp/Accounts%20Lens:{label}?secret={secret}&issuer=Accounts%20Lens&algorithm=SHA1&digits=6&period=30");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public async Task<LoginTotpStatus> EnableAsync(EnableLoginTotpRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        await CheckAttemptsAsync("setup", user.Id);
        var cacheKey = SetupKey(user.Id, request.SetupId);
        var setup = await cache.GetAsync<SetupFlow>(cacheKey);
        if (user.LoginTotpBindingId.HasValue || setup is null || setup.ExpiresAt <= clock.GetUtcNow() ||
            setup.PasswordStamp != PasswordStamp(user))
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);

        var step = ValidateCode(user.Id, request.SetupId, setup.Ciphertext, request.Code);
        if (!await cache.CompareExchangeAsync(cacheKey, setup, null, FlowLifetime))
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);

        user.LoginTotpBindingId = request.SetupId;
        user.LoginTotpCiphertext = setup.Ciphertext;
        user.LoginTotpLastStep = step;
        await SaveBindingAsync(SecurityEventType.LoginTotpEnabled, ct);
        return new LoginTotpStatus(true);
    }

    public async Task<LoginTotpStatus> DisableAsync(DisableLoginTotpRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        await CheckAttemptsAsync("setup", user.Id);
        RequirePassword(user, request.CurrentPassword);
        if (!user.LoginTotpBindingId.HasValue)
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);

        ValidateActiveCode(user, request.Code);
        user.LoginTotpBindingId = null;
        user.LoginTotpCiphertext = null;
        user.LoginTotpLastStep = null;
        await SaveBindingAsync(SecurityEventType.LoginTotpDisabled, ct);
        return new LoginTotpStatus(false);
    }

    public async Task<LoginTotpChallenge> IssueLoginAsync(UserEntity user, Guid bindingId)
    {
        var id = Guid.NewGuid();
        await cache.SetAsync(LoginKey(id),
            new LoginFlow(user.Id, bindingId, PasswordStamp(user), clock.GetUtcNow() + FlowLifetime), FlowLifetime);
        return new LoginTotpChallenge(id);
    }

    public async Task<UserEntity> AcceptLoginAsync(CompleteTotpLoginRequest request, CancellationToken ct)
    {
        var key = LoginKey(request.ChallengeId);
        var flow = await cache.GetAsync<LoginFlow>(key);
        if (flow is null || flow.ExpiresAt <= clock.GetUtcNow())
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);

        await CheckAttemptsAsync("login", flow.UserId);
        var user = await users.FindAsync(flow.UserId, ct);
        if (user is null || user.LoginTotpBindingId != flow.BindingId || PasswordStamp(user) != flow.PasswordStamp)
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);

        var step = ValidateActiveCode(user, request.Code);
        if (!await cache.CompareExchangeAsync(key, flow, null, FlowLifetime))
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);

        // AuthService persists the consumed step with the successful sign-in event.
        user.LoginTotpLastStep = step;
        return user;
    }

    private async Task<UserEntity> CurrentUserAsync(CancellationToken ct)
    {
        if (current.UserId is { } id && await users.FindAsync(id, ct) is { } user)
            return user;
        throw new LoginTotpException(LoginTotpFailure.AuthenticationRequired);
    }

    private async Task SaveBindingAsync(SecurityEventType type, CancellationToken ct)
    {
        await events.SecurityAsync(type, EventResult.Success, cancellationToken: ct);
        try
        {
            await users.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new LoginTotpException(LoginTotpFailure.FlowInvalid);
        }
    }

    private async Task CheckAttemptsAsync(string purpose, Guid userId)
    {
        if (await cache.IncrementAsync($"login-totp:attempts:{purpose}:{userId:N}", AttemptWindow) > 5)
            throw new LoginTotpException(LoginTotpFailure.RateLimited);
    }

    private static void RequirePassword(UserEntity user, string password)
    {
        if (!PasswordHasher.Verify(password, user.PasswordHash))
            throw new LoginTotpException(LoginTotpFailure.IncorrectPassword);
    }

    private long ValidateActiveCode(UserEntity user, string code)
    {
        var step = ValidateCode(user.Id, user.LoginTotpBindingId!.Value, user.LoginTotpCiphertext, code);
        if (step <= user.LoginTotpLastStep)
            throw new LoginTotpException(LoginTotpFailure.InvalidCode);
        return step;
    }

    private long ValidateCode(Guid userId, Guid bindingId, byte[]? ciphertext, string code)
    {
        if (!cryptography.Available || ciphertext is null)
            throw new LoginTotpException(LoginTotpFailure.Unavailable);

        byte[] secret;
        try
        {
            secret = cryptography.Unprotect(ciphertext, SecretContext(userId, bindingId));
        }
        catch (CryptographicException)
        {
            throw new LoginTotpException(LoginTotpFailure.Unavailable);
        }

        try
        {
            return LoginTotp.Match(secret, code, clock.GetUtcNow()) ??
                throw new LoginTotpException(LoginTotpFailure.InvalidCode);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private static string LoginKey(Guid id) => $"login-totp:login:{id:N}";

    private string SetupKey(Guid userId, Guid id) =>
        $"login-totp:setup:{userId:N}:{id:N}:{Fingerprint(current.SessionId!)}";

    private static string SecretContext(Guid userId, Guid bindingId) =>
        $"login-totp:secret:1:{userId:N}:{bindingId:N}";

    private static string PasswordStamp(UserEntity user) => Fingerprint(user.PasswordHash);

    private static string Fingerprint(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private sealed record LoginFlow(Guid UserId, Guid BindingId, string PasswordStamp, DateTimeOffset ExpiresAt);
    private sealed record SetupFlow(byte[] Ciphertext, string PasswordStamp, DateTimeOffset ExpiresAt);
}

internal sealed class LoginTotpException(LoginTotpFailure reason) : Exception
{
    public LoginTotpFailure Reason { get; } = reason;
}

internal enum LoginTotpFailure
{
    AuthenticationRequired,
    IncorrectPassword,
    AlreadyEnabled,
    InvalidCode,
    FlowInvalid,
    RateLimited,
    Unavailable
}
