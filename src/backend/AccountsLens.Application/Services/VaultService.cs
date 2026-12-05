using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AccountsLens.Application.Api;
using AccountsLens.Application.Auth;
using AccountsLens.Application.Domain;
using AccountsLens.Application.Events;
using AccountsLens.Application.Persistence;
using AccountsLens.Application.Persistence.Configurations;
using AccountsLens.Application.Persistence.Models;
using AccountsLens.Application.Persistence.Repositories;
using AccountsLens.Application.Persistence.Transactions;
using AccountsLens.Contracts;
using AccountsLens.Contracts.Auth;
using AccountsLens.Contracts.Vault;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AccountsLens.Application.Services;

internal sealed class VaultService(VaultRepository repository, AccountsLensDbContext database,
    ITransactionExecutor transactions,
    IEventService events, VaultCryptography cryptography, TimeProvider clock, VaultUnlockService unlock,
    PasskeyService passkeys)
{
    public Task<VaultAccountReceipt> CreateAsync(Guid ownerId, CreateVaultAccount request,
        VaultOperation? operation, CancellationToken cancellationToken)
    {
        var accountId = Guid.CreateVersion7();
        var ids = RevisionIds.Create();
        var now = clock.GetUtcNow();
        return WriteAsync(operation, (service, ct) =>
            service.CreateCoreAsync(accountId, ownerId, request, ids, now, ct), cancellationToken);
    }

    public async Task<VaultAccountReceipt> UpdateAsync(Guid ownerId, Guid accountId, UpdateVaultAccount request,
        VaultOperation? operation, CancellationToken cancellationToken)
    {
        var ids = RevisionIds.Create();
        var now = clock.GetUtcNow();
        try
        {
            return await WriteAsync(operation, (service, ct) =>
                service.UpdateCoreAsync(ownerId, accountId, request, ids, now, ct), cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: VaultCredentialVersionConfiguration.RevisionIndex
        })
        {
            // A concurrent update can claim the same credential revision before EF checks the account token.
            throw VaultErrors.RevisionConflict();
        }
    }

    public async Task DeleteAsync(Guid ownerId, Guid accountId, DeleteVaultAccount request,
        CancellationToken cancellationToken)
    {
        var account = await GetDeletionTargetAsync(ownerId, accountId, request.ExpectedRevision, cancellationToken);
        if (!await unlock.VerifyPasswordAsync(request.CurrentPassword, cancellationToken))
        {
            throw await RecordDeletionFailureAsync("本站登录密码错误", cancellationToken);
        }

        await DeleteVerifiedAsync(account, cancellationToken);
    }

    public async Task<PasskeyOptions> DeletePasskeyOptionsAsync(Guid ownerId, Guid accountId,
        StartVaultAccountDeletion request, CancellationToken cancellationToken)
    {
        var account = await GetAsync(ownerId, accountId, cancellationToken);
        RequireRevision(account.Revision, request.ExpectedRevision);
        return await passkeys.OptionsAsync(PasskeyPurpose.VaultDelete, cancellationToken,
            new PasskeyChallenges.VaultDeletion(accountId, account.Revision));
    }

    public async Task DeleteWithPasskeyAsync(Guid ownerId, Guid accountId, FinishPasskey request,
        CancellationToken cancellationToken)
    {
        var revision = await passkeys.VerifyVaultDeletionAsync(accountId, request, cancellationToken)
            ?? throw await RecordDeletionFailureAsync(PasskeyService.VerificationFailed, cancellationToken);
        var account = await GetDeletionTargetAsync(ownerId, accountId, revision, cancellationToken);
        await DeleteVerifiedAsync(account, cancellationToken);
    }

    private async Task<VaultAccount> GetDeletionTargetAsync(Guid ownerId, Guid accountId, long revision,
        CancellationToken cancellationToken)
    {
        var account = await repository.FindTrackedAccountAsync(ownerId, accountId, cancellationToken)
            ?? throw VaultErrors.AccountNotFound();
        RequireRevision(account.Revision, revision);
        return account;
    }

    private async Task<ApiException> RecordDeletionFailureAsync(string message, CancellationToken cancellationToken)
    {
        await events.SecurityAsync(SecurityEventType.VaultAccountDeleteFailed, EventResult.Denied,
            cancellationToken: cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        return new ApiException(HttpStatusCode.Forbidden, ErrorCode.InvalidCredentials, message);
    }

    private async Task DeleteVerifiedAsync(VaultAccount account, CancellationToken cancellationToken)
    {
        repository.Remove(account);
        await events.AuditAsync(AuditAction.VaultAccountDeleted, AuditResourceType.VaultAccount,
            account.Id.ToString(), EventResult.Success, cancellationToken: cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    public Task<PagedResult<VaultAccountSummary>> ListAsync(Guid ownerId, int page, int pageSize,
        CancellationToken cancellationToken) =>
        repository.ListAsync(ownerId, page, pageSize, cancellationToken);

    public async Task<VaultAccountSummary> GetAsync(Guid ownerId, Guid accountId, CancellationToken cancellationToken) =>
        await repository.FindSummaryAsync(ownerId, accountId, cancellationToken)
            ?? throw VaultErrors.AccountNotFound();

    public async Task<PagedResult<VaultHistoryEntry>> HistoryAsync(Guid ownerId, Guid accountId, int page,
        int pageSize, bool currentOnly, CredentialKind? kind, CancellationToken cancellationToken) =>
        await repository.FindHistoryAsync(ownerId, accountId, page, pageSize, currentOnly, kind, cancellationToken)
            ?? throw VaultErrors.AccountNotFound();

    public async Task<VaultCredentialValue> RevealAsync(Guid ownerId, Guid accountId, Guid versionId,
        CancellationToken cancellationToken)
    {
        await RequireUnlockedAsync(ownerId, accountId, cancellationToken);
        var version = RequireCredential(await repository.FindVersionAsync(ownerId, accountId, versionId,
            cancellationToken));
        var result = ReadCredential(version, ownerId);
        await AuditDisclosureAsync(AuditAction.VaultCredentialRevealed, version.Id, cancellationToken);
        return result;
    }

    public async Task<VaultCredentialValue> GetSshPublicKeyAsync(Guid ownerId, Guid accountId, Guid versionId,
        CancellationToken cancellationToken)
    {
        var key = await repository.FindSshPublicKeyAsync(ownerId, accountId, versionId, cancellationToken)
            ?? throw VaultErrors.CredentialNotFound();
        var plaintext = cryptography.Unprotect(key.Payload,
            VaultCryptography.SshPublicKeyContext(ownerId, accountId, versionId, key.Revision));
        try
        {
            return new VaultCredentialValue(CredentialKind.SshKeyPair, Encoding.UTF8.GetString(plaintext));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public async Task<VaultTotpCode> GenerateTotpAsync(Guid ownerId, Guid accountId, CancellationToken cancellationToken)
    {
        await RequireUnlockedAsync(ownerId, accountId, cancellationToken);
        var version = RequireCredential(await repository.FindLatestTotpAsync(ownerId, accountId, cancellationToken));
        var totp = ReadCredential(version, ownerId).Totp!;
        var result = VaultTotp.Generate(totp, clock.GetUtcNow());
        await AuditDisclosureAsync(AuditAction.VaultTotpGenerated, version.Id, cancellationToken);
        return result;
    }

    public async Task<VaultAccountReceipt> PurgeAsync(Guid ownerId, Guid accountId, Guid versionId,
        VaultOperation? operation, CancellationToken cancellationToken)
    {
        await RequireUnlockedAsync(ownerId, accountId, cancellationToken);
        return await WriteAsync(operation, (service, ct) => service.PurgeCoreAsync(ownerId, accountId, versionId, ct),
            cancellationToken);
    }

    private async Task RequireUnlockedAsync(Guid ownerId, Guid accountId, CancellationToken cancellationToken)
    {
        if (await unlock.IsUnlockedAsync())
        {
            return;
        }

        if (!await repository.AccountExistsAsync(ownerId, accountId, cancellationToken))
        {
            throw VaultErrors.AccountNotFound();
        }

        throw VaultErrors.Locked();
    }

    private static VaultCredentialVersion RequireCredential(VaultRepository.CredentialLookup? match)
    {
        var ownedAccount = match ?? throw VaultErrors.AccountNotFound();
        return ownedAccount.Version ?? throw VaultErrors.CredentialNotFound();
    }

    private async Task<VaultAccountReceipt> CreateCoreAsync(Guid accountId, Guid ownerId, CreateVaultAccount request,
        RevisionIds ids, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var account = new VaultAccount
        {
            Id = accountId,
            OwnerId = ownerId,
            Kind = request.Kind,
            Provider = request.Provider,
            DisplayName = request.DisplayName.Trim(),
            Note = NormalizeNote(request.Note),
            MaskedLoginName = request.LoginName is { } loginName ? Mask(loginName) : null,
            HasPassword = request.Password is not null,
            HasTotp = request.Totp is not null,
            Revision = 1,
            CreatedAt = now,
            UpdatedAt = now
        };
        repository.Add(account);

        var changed = new List<Guid>();
        if (request.SshKey is { } pair)
        {
            changed.Add(AppendSshKeyPair(account, ids.SshKeyPair, pair, false));
        }
        else
        {
            changed.Add(AppendText(account, ids.LoginName, CredentialKind.LoginName, request.LoginName, false));
            if (request.Password is not null)
            {
                changed.Add(AppendText(account, ids.Password, CredentialKind.Password, request.Password, false));
            }

            if (request.Totp is not null)
            {
                changed.Add(AppendTotp(account, ids.Totp, request.Totp, false));
            }
        }

        await AuditWriteAsync(AuditAction.VaultAccountCreated, accountId, changed, cancellationToken);
        return new VaultAccountReceipt(accountId, account.Revision);
    }

    private async Task<VaultAccountReceipt> UpdateCoreAsync(Guid ownerId, Guid accountId, UpdateVaultAccount request,
        RevisionIds ids, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var account = await repository.FindTrackedAccountAsync(ownerId, accountId, cancellationToken)
            ?? throw VaultErrors.AccountNotFound();
        RequireRevision(account.Revision, request.ExpectedRevision);

        var websiteFields = request.Provider is not null || request.LoginName is not null ||
            request.Password is not null || request.Totp is not null;
        if (account.Kind == VaultAccountKind.SshKey ? websiteFields : request.SshKey is not null)
        {
            throw VaultErrors.InvalidAccountFields();
        }

        var hadPassword = account.HasPassword;
        var hadTotp = account.HasTotp;
        if (request.Password is not null)
        {
            account.HasPassword = request.Password.Value is not null;
        }

        if (request.Totp is not null)
        {
            account.HasTotp = request.Totp.Value is not null;
        }

        account.IsStarred = request.IsStarred ?? account.IsStarred;
        account.Provider = request.Provider ?? account.Provider;
        account.DisplayName = request.DisplayName?.Trim() ?? account.DisplayName;
        if (request.Note is not null)
        {
            account.Note = NormalizeNote(request.Note);
        }

        account.MaskedLoginName = request.LoginName is null ? account.MaskedLoginName : Mask(request.LoginName);
        account.Revision++;
        account.UpdatedAt = now;

        var changed = new List<Guid>();
        if (request.LoginName is not null)
        {
            changed.Add(AppendText(account, ids.LoginName, CredentialKind.LoginName, request.LoginName, true));
        }

        if (request.Password is { } password && (password.Value is not null || hadPassword))
        {
            changed.Add(AppendText(account, ids.Password, CredentialKind.Password, password.Value, hadPassword));
        }

        if (request.Totp is { } totp && (totp.Value is not null || hadTotp))
        {
            changed.Add(AppendTotp(account, ids.Totp, totp.Value, hadTotp));
        }

        if (request.SshKey is { } pair)
        {
            changed.Add(AppendSshKeyPair(account, ids.SshKeyPair, pair, true));
        }

        await AuditWriteAsync(AuditAction.VaultAccountUpdated, accountId, changed, cancellationToken);
        return new VaultAccountReceipt(account.Id, account.Revision);
    }

    private async Task<VaultAccountReceipt> PurgeCoreAsync(Guid ownerId, Guid accountId, Guid versionId,
        CancellationToken cancellationToken)
    {
        var target = await repository.FindPurgeTargetAsync(ownerId, accountId, versionId, cancellationToken)
            ?? throw VaultErrors.AccountNotFound();
        if (target.VersionId is null)
        {
            throw VaultErrors.CredentialNotFound();
        }

        if (!target.HasNewer)
        {
            throw new ApiException(HttpStatusCode.Conflict, ErrorCode.VaultCredentialInUse, "当前版本不能清除");
        }

        var deleted = await repository.DeleteVersionAsync(accountId, versionId, cancellationToken);
        if (deleted == 0)
        {
            throw VaultErrors.RevisionConflict();
        }

        await events.AuditAsync(AuditAction.VaultHistoryPurged, AuditResourceType.VaultCredentialVersion,
            versionId.ToString(), EventResult.Success, cancellationToken: cancellationToken);
        return new VaultAccountReceipt(accountId, target.Revision);
    }

    private Task AuditWriteAsync(AuditAction action, Guid accountId, List<Guid> versions,
        CancellationToken cancellationToken)
    {
        return events.AuditAsync(action, AuditResourceType.VaultAccount, accountId.ToString(), EventResult.Success,
            JsonSerializer.Serialize(new { versionIds = versions }), cancellationToken: cancellationToken);
    }

    private async Task AuditDisclosureAsync(AuditAction action, Guid versionId, CancellationToken cancellationToken)
    {
        await events.AuditAsync(action, AuditResourceType.VaultCredentialVersion, versionId.ToString(),
            EventResult.Success, cancellationToken: cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    private Guid AppendText(VaultAccount account, Guid id, CredentialKind kind, string? value, bool existed) =>
        AppendVersion(account, id, kind, value is null ? null : Encoding.UTF8.GetBytes(value), existed);

    private Guid AppendTotp(VaultAccount account, Guid id, TotpCredential? totp, bool existed) =>
        AppendVersion(account, id, CredentialKind.Totp,
            totp is null ? null : JsonSerializer.SerializeToUtf8Bytes(totp, ContractJson.Options), existed);

    private Guid AppendSshKeyPair(VaultAccount account, Guid id, SshKeyPair pair, bool existed)
    {
        account.SshFingerprint = SshKeyFormat.Fingerprint(pair.PublicKey, pair.PrivateKey)
            ?? throw VaultErrors.InvalidSshKeyPair();
        var publicKey = Protect(Encoding.UTF8.GetBytes(pair.PublicKey),
            VaultCryptography.SshPublicKeyContext(account.OwnerId, account.Id, id, account.Revision));
        return AppendVersion(account, id, CredentialKind.SshKeyPair, Encoding.UTF8.GetBytes(pair.PrivateKey),
            existed, publicKey);
    }

    private byte[] Protect(byte[] plaintext, string context)
    {
        try
        {
            return cryptography.Protect(plaintext, context);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private Guid AppendVersion(VaultAccount account, Guid id, CredentialKind kind, byte[]? plaintext, bool existed,
        byte[]? sshPublicKeyPayload = null)
    {
        var version = new VaultCredentialVersion
        {
            Id = id,
            AccountId = account.Id,
            Kind = kind,
            Revision = account.Revision,
            SshPublicKeyPayload = sshPublicKeyPayload,
            Change = plaintext is null ? CredentialChange.Removed :
                existed ? CredentialChange.Replaced : CredentialChange.Added,
            ChangedAt = account.UpdatedAt,
            ChangedByUserId = account.OwnerId
        };

        if (plaintext is not null)
        {
            version.Payload = Protect(plaintext, VaultCryptography.CredentialContext(version, account.OwnerId));
        }

        repository.Add(version);
        return id;
    }

    private VaultCredentialValue ReadCredential(VaultCredentialVersion version, Guid ownerId)
    {
        if (version.Change == CredentialChange.Removed)
        {
            throw VaultErrors.CredentialNotFound();
        }

        var plaintext = cryptography.Unprotect(version.Payload!,
            VaultCryptography.CredentialContext(version, ownerId));
        try
        {
            return version.Kind == CredentialKind.Totp
                ? new VaultCredentialValue(version.Kind,
                    Totp: JsonSerializer.Deserialize<TotpCredential>(plaintext, ContractJson.Options))
                : new VaultCredentialValue(version.Kind, Encoding.UTF8.GetString(plaintext));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private Task<VaultAccountReceipt> WriteAsync(VaultOperation? operation,
        Func<VaultService, CancellationToken, Task<VaultAccountReceipt>> write, CancellationToken cancellationToken)
    {
        return transactions.ExecuteAsync<VaultService, VaultAccountReceipt>(
            (service, ct) => service.WriteCoreAsync(operation, write, ct), cancellationToken: cancellationToken);
    }

    private async Task<VaultAccountReceipt> WriteCoreAsync(VaultOperation? operation,
        Func<VaultService, CancellationToken, Task<VaultAccountReceipt>> write, CancellationToken cancellationToken)
    {
        if (operation is null)
        {
            return await write(this, cancellationToken);
        }

        var saved = await repository.LockAndFindReceiptAsync(operation.Scope, cancellationToken);
        var context = $"vault:receipt:1:{operation.Scope}";
        if (saved is not null)
        {
            var original = cryptography.Unprotect(saved.Fingerprint, context);
            try
            {
                if (!CryptographicOperations.FixedTimeEquals(original, operation.Fingerprint))
                {
                    throw new ApiException(HttpStatusCode.Conflict, ErrorCode.IdempotencyKeyReused,
                        "幂等键已用于不同请求");
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(original);
            }

            return new VaultAccountReceipt(saved.AccountId, saved.Revision);
        }

        var result = await write(this, cancellationToken);
        repository.Add(new VaultWriteReceipt
        {
            Scope = operation.Scope,
            Fingerprint = cryptography.Protect(operation.Fingerprint, context),
            AccountId = result.Id,
            Revision = result.Revision
        });
        return result;
    }

    private static void RequireRevision(long actual, long expected)
    {
        if (actual != expected)
        {
            throw VaultErrors.RevisionConflict();
        }
    }

    private static string? NormalizeNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? null : note.Trim().ReplaceLineEndings("\n");

    private static string Mask(string loginName)
    {
        var characters = loginName.EnumerateRunes();
        characters.MoveNext();
        var first = characters.Current;
        return characters.MoveNext() ? $"{first}***" : "***";
    }

    private sealed record RevisionIds(Guid LoginName, Guid Password, Guid Totp, Guid SshKeyPair)
    {
        public static RevisionIds Create() =>
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
    }
}

internal sealed record VaultOperation(string Scope, byte[] Fingerprint);
