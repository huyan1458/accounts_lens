using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using AccountsLens.Application.Api;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Events;
using AccountsLens.Application.Options;
using AccountsLens.Application.Persistence.Caching;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Contracts;
using AccountsLens.Contracts.Auth;
using AccountsLens.Contracts.Vault;
using Fido2NetLib;
using Fido2NetLib.Objects;

namespace AccountsLens.Application.Services;

internal sealed class PasskeyService(PasskeySite site, PasskeyChallenges flows, PasskeyRepository keys,
    ICurrentUser current, ICacheRepository cache, IEventService events, AuthService auth,
    VaultUnlockService vault, TimeProvider clock)
{
    internal const string VerificationFailed = "通行密钥验证失败或已过期，请重试";
    private Guid Owner => current.UserId!.Value;
    private Fido2 Provider => site.Provider ?? throw Invalid();
    private static ApiException Invalid() => new(HttpStatusCode.Forbidden, ErrorCode.InvalidCredentials,
        VerificationFailed);

    public Task<List<PasskeyInfo>> ListAsync(CancellationToken ct) => keys.ListAsync(Owner, ct);

    private async Task<UserEntity> ConfirmAsync(string? password, CancellationToken ct)
    {
        if (await cache.IncrementAsync($"passkey-management:{Owner:N}", TimeSpan.FromMinutes(1)) > 5)
            throw new ApiException(HttpStatusCode.TooManyRequests, ErrorCode.RateLimitExceeded, "请稍后重试");
        var user = await keys.UserAsync(Owner, ct);
        if (user == null || string.IsNullOrEmpty(password) || !PasswordHasher.Verify(password, user.PasswordHash))
            throw new ApiException(HttpStatusCode.Forbidden, ErrorCode.InvalidCredentials, "本站登录密码错误");
        return user;
    }

    private async Task<PublicKeyCredentialDescriptor[]> DescriptorsAsync(CancellationToken ct) =>
        (await keys.IdsAsync(Owner, ct)).Select(id => new PublicKeyCredentialDescriptor(id)).ToArray();

    public async Task<PasskeyOptions> RegisterOptionsAsync(RegisterPasskey request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var user = await ConfirmAsync(request.Password, ct);
        var options = Provider.RequestNewCredential(new()
        {
            User = new Fido2User { Id = Owner.ToByteArray(), Name = user.Email, DisplayName = user.DisplayName },
            ExcludeCredentials = await DescriptorsAsync(ct),
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required, UserVerification = UserVerificationRequirement.Required
            },
            AttestationPreference = AttestationConveyancePreference.None
        });
        return await flows.IssueAsync(PasskeyPurpose.Register, options.ToJson(), name);
    }

    public async Task RegisterAsync(FinishPasskey request, CancellationToken ct)
    {
        var flow = await flows.TakeAsync(PasskeyPurpose.Register, request.FlowId) ?? throw Invalid();
        RegisteredPublicKeyCredential result;
        try
        {
            result = await Provider.MakeNewCredentialAsync(new()
            {
                AttestationResponse = Read<AuthenticatorAttestationRawResponse>(request),
                OriginalOptions = CredentialCreateOptions.FromJson(flow.Options),
                IsCredentialIdUniqueToUserCallback = async (args, token) =>
                    await keys.FindAsync(args.CredentialId, token) == null
            }, ct);
        }
        catch (Exception ex) when (InvalidResponse(ex)) { throw Invalid(); }

        var key = new Passkey { UserId = Owner, Name = flow.Name!, CredentialId = result.Id,
            PublicKey = result.PublicKey, SignCount = result.SignCount, CreatedAt = clock.GetUtcNow() };
        keys.Add(key);
        await SaveChangeAsync(key, AuditAction.PasskeyAdded, ct);
    }

    public async Task RenameAsync(Guid id, RenamePasskey request, CancellationToken ct)
    {
        var key = await keys.OwnedAsync(Owner, id, ct) ?? throw Invalid();
        key.Name = request.Name.Trim();
        await SaveChangeAsync(key, AuditAction.PasskeyRenamed, ct);
    }

    public async Task DeleteAsync(Guid id, DeletePasskey request, CancellationToken ct)
    {
        await ConfirmAsync(request.Password, ct);
        var key = await keys.OwnedAsync(Owner, id, ct) ?? throw Invalid();
        keys.Remove(key);
        await SaveChangeAsync(key, AuditAction.PasskeyRemoved, ct);
    }

    private async Task SaveChangeAsync(Passkey key, AuditAction action, CancellationToken ct)
    {
        await events.AuditAsync(action, AuditResourceType.Passkey, key.Id.ToString(), EventResult.Success,
            cancellationToken: ct);
        await keys.SaveAsync(ct);
    }

    public async Task<PasskeyOptions> OptionsAsync(PasskeyPurpose purpose, CancellationToken ct,
        PasskeyChallenges.VaultDeletion? deletion = null)
    {
        var allowed = purpose == PasskeyPurpose.Login ? [] : await DescriptorsAsync(ct);
        if (purpose != PasskeyPurpose.Login && allowed.Length == 0)
            throw new ApiException(HttpStatusCode.Forbidden,
                purpose == PasskeyPurpose.Unlock ? ErrorCode.VaultUnlockFailed : ErrorCode.InvalidCredentials,
                "尚未绑定通行密钥，请使用密码");
        var options = Provider.GetAssertionOptions(new()
        {
            AllowedCredentials = allowed, UserVerification = UserVerificationRequirement.Required
        });
        return await flows.IssueAsync(purpose, options.ToJson(), deletion: deletion);
    }

    public async Task<LoginResult> LoginAsync(FinishPasskey request, IPAddress? remoteAddress, SessionClient client,
        CancellationToken ct)
    {
        var user = await VerifyAsync(PasskeyPurpose.Login, request, ct);
        if (user != null && await auth.CreateSessionAsync(user, LoginMethod.Passkey, remoteAddress, client, ct) is { } login)
        {
            return login;
        }
        await events.SecurityAsync(SecurityEventType.LoginFailed, EventResult.Denied, cancellationToken: ct);
        await keys.SaveAsync(ct);
        throw new ApiException(HttpStatusCode.Unauthorized, ErrorCode.InvalidCredentials, VerificationFailed);
    }

    public async Task<VaultUnlockResult> UnlockAsync(FinishPasskey request, CancellationToken ct)
    {
        await vault.CheckLimitAsync();
        var user = await VerifyAsync(PasskeyPurpose.Unlock, request, ct);
        return await vault.CompleteAsync(user != null, VerificationFailed, ct);
    }

    public async Task<long?> VerifyVaultDeletionAsync(Guid accountId, FinishPasskey request, CancellationToken ct)
    {
        await vault.CheckLimitAsync();
        var flow = await flows.TakeAsync(PasskeyPurpose.VaultDelete, request.FlowId, accountId);
        if (flow?.Deletion is not { } deletion ||
            await VerifyAssertionAsync(PasskeyPurpose.VaultDelete, request, flow, ct) is null)
            return null;

        return deletion.Revision;
    }

    private async Task<UserEntity?> VerifyAsync(PasskeyPurpose purpose, FinishPasskey request, CancellationToken ct)
    {
        var flow = await flows.TakeAsync(purpose, request.FlowId);
        return flow is null ? null : await VerifyAssertionAsync(purpose, request, flow, ct);
    }

    private async Task<UserEntity?> VerifyAssertionAsync(PasskeyPurpose purpose, FinishPasskey request,
        PasskeyChallenges.Challenge flow, CancellationToken ct)
    {
        try
        {
            var response = Read<AuthenticatorAssertionRawResponse>(request);
            if (response.RawId is not { Length: > 0 and <= 1023 }) return null;
            var key = await keys.FindAsync(response.RawId, ct);
            if (key == null || (purpose != PasskeyPurpose.Login && key.UserId != Owner)) return null;
            var handle = key.UserId.ToByteArray();
            if (purpose == PasskeyPurpose.Login && response.Response?.UserHandle?.SequenceEqual(handle) != true)
                return null;
            var result = await Provider.MakeAssertionAsync(new()
            {
                AssertionResponse = response, OriginalOptions = AssertionOptions.FromJson(flow.Options),
                StoredPublicKey = key.PublicKey, StoredSignatureCounter = checked((uint)key.SignCount),
                IsUserHandleOwnerOfCredentialIdCallback = (args, _) =>
                    Task.FromResult(args.UserHandle.SequenceEqual(handle) && args.CredentialId.SequenceEqual(key.CredentialId))
            }, ct);
            var user = await keys.UserAsync(key.UserId, ct);
            if (user == null) return null;
            // The caller commits usage with the verified operation.
            key.SignCount = result.SignCount;
            key.LastUsedAt = clock.GetUtcNow();
            return user;
        }
        catch (Exception ex) when (InvalidResponse(ex)) { return null; }
    }

    private static T Read<T>(FinishPasskey request) where T : class
    {
        var value = request.Credential;
        if (value.ValueKind != JsonValueKind.Object ||
            !value.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String || !type.ValueEquals("public-key") ||
            !value.TryGetProperty("response", out var response) || response.ValueKind != JsonValueKind.Object)
            throw new JsonException();
        foreach (var field in typeof(T) == typeof(AuthenticatorAssertionRawResponse)
                     ? new[] { "clientDataJSON", "authenticatorData", "signature" }
                     : new[] { "clientDataJSON", "attestationObject" })
        {
            if (!response.TryGetProperty(field, out var part) || part.ValueKind != JsonValueKind.String ||
                string.IsNullOrEmpty(part.GetString())) throw new JsonException();
        }
        return value.Deserialize<T>(JsonSerializerOptions.Web) ?? throw new JsonException();
    }

    private static bool InvalidResponse(Exception ex) => ex is Fido2VerificationException or JsonException
        or FormatException or CryptographicException or ArgumentException or System.Formats.Cbor.CborContentException;
}
