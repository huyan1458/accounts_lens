namespace AccountsLens.Contracts.Vault;

public enum CredentialKind
{
    LoginName,
    Password,
    Totp
}

public enum CredentialChange
{
    Added,
    Replaced,
    Removed
}

public enum TotpAlgorithm
{
    Sha1,
    Sha256,
    Sha512
}

public sealed record TotpCredential(string Secret, TotpAlgorithm Algorithm = TotpAlgorithm.Sha1,
    int Digits = 6, int PeriodSeconds = 30)
{
    public override string ToString() => nameof(TotpCredential);
}

public sealed record CreateVaultAccount(string Provider, string DisplayName, string LoginName,
    string? Password = null, TotpCredential? Totp = null)
{
    public override string ToString() => nameof(CreateVaultAccount);
}

public sealed record PasswordUpdate(string? Value)
{
    public override string ToString() => nameof(PasswordUpdate);
}

public sealed record TotpUpdate(TotpCredential? Value);

public sealed record UpdateVaultAccount(long ExpectedRevision, string? Provider = null,
    string? DisplayName = null, string? LoginName = null, PasswordUpdate? Password = null, TotpUpdate? Totp = null,
    bool? IsStarred = null)
{
    public override string ToString() => nameof(UpdateVaultAccount);
}

public sealed record UnlockVault(string Password)
{
    public override string ToString() => nameof(UnlockVault);
}

public sealed record VaultUnlockResult(DateTimeOffset ExpiresAt);

public sealed record VaultAccountReceipt(Guid Id, long Revision);

public sealed record VaultAccountSummary(Guid Id, string Provider, string DisplayName, string MaskedLoginName,
    bool HasPassword, bool HasTotp, bool IsStarred, long Revision, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record VaultHistoryEntry(Guid Id, CredentialKind Kind, CredentialChange Change, long Revision,
    DateTimeOffset ChangedAt, Guid ChangedByUserId, bool IsCurrent);

public sealed record VaultCredentialValue(CredentialKind Kind, string? Value = null, TotpCredential? Totp = null)
{
    public override string ToString() => nameof(VaultCredentialValue);
}

public sealed record VaultTotpCode(string Code, DateTimeOffset ExpiresAt)
{
    public override string ToString() => nameof(VaultTotpCode);
}
