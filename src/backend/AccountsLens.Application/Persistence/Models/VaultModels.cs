using AccountsLens.Contracts.Vault;

namespace AccountsLens.Application.Persistence.Models;

internal sealed class VaultAccount
{
    public Guid Id { get; init; }
    public Guid OwnerId { get; init; }
    public VaultAccountKind Kind { get; init; }
    public string? Provider { get; set; }
    public string DisplayName { get; set; } = null!;
    public string? Note { get; set; }
    public string? MaskedLoginName { get; set; }
    public string? SshFingerprint { get; set; }
    public bool IsStarred { get; set; }
    public bool HasPassword { get; set; }
    public bool HasTotp { get; set; }
    public long Revision { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}

internal sealed class VaultCredentialVersion
{
    public Guid Id { get; init; }
    public Guid AccountId { get; init; }
    public CredentialKind Kind { get; init; }
    public CredentialChange Change { get; init; }
    public long Revision { get; init; }
    public byte[]? Payload { get; set; }
    public byte[]? SshPublicKeyPayload { get; set; }
    public DateTimeOffset ChangedAt { get; init; }
    public Guid ChangedByUserId { get; init; }
}

internal sealed class VaultWriteReceipt
{
    public string Scope { get; init; } = null!;
    public byte[] Fingerprint { get; init; } = null!;
    public Guid AccountId { get; init; }
    public long Revision { get; init; }
}
