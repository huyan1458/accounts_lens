using AccountsLens.Application.Persistence.Models;
using AccountsLens.Contracts.Vault;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccountsLens.Application.Persistence.Configurations;

internal sealed class VaultAccountConfiguration : IEntityTypeConfiguration<VaultAccount>
{
    public void Configure(EntityTypeBuilder<VaultAccount> builder)
    {
        builder.ToTable("vault_accounts", table => table.HasCheckConstraint("ck_vault_accounts_kind_fields",
            "(kind = 'Website' AND provider IS NOT NULL AND masked_login_name IS NOT NULL AND ssh_fingerprint IS NULL) OR " +
            "(kind = 'SshKey' AND provider IS NULL AND masked_login_name IS NULL AND ssh_fingerprint IS NOT NULL " +
            "AND NOT has_password AND NOT has_totp)"));
        builder.HasKey(account => account.Id).HasName("pk_vault_accounts");
        builder.Property(account => account.Kind).HasConversion<string>().HasMaxLength(16)
            .HasDefaultValue(VaultAccountKind.Website);
        builder.Property(account => account.Provider).HasMaxLength(48);
        builder.Property(account => account.DisplayName).HasMaxLength(120).IsRequired();
        builder.Property(account => account.Note).HasMaxLength(1000);
        builder.Property(account => account.MaskedLoginName).HasMaxLength(16);
        builder.Property(account => account.SshFingerprint).HasMaxLength(50);
        builder.Property(account => account.IsStarred).HasDefaultValue(false);
        builder.Property(account => account.Revision).IsConcurrencyToken();
        builder.HasOne<UserEntity>().WithMany().HasForeignKey(account => account.OwnerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_vault_accounts_user_entity_owner_id");
        builder.HasIndex(account => new { account.OwnerId, account.UpdatedAt, account.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_vault_accounts_owner_updated_id");
    }
}

internal sealed class VaultCredentialVersionConfiguration : IEntityTypeConfiguration<VaultCredentialVersion>
{
    public const string RevisionIndex = "ux_vault_credential_versions_account_kind_revision";

    public void Configure(EntityTypeBuilder<VaultCredentialVersion> builder)
    {
        builder.ToTable("vault_credential_versions", table =>
        {
            table.HasCheckConstraint("ck_vault_credential_versions_payload",
                "(change = 'Removed' AND payload IS NULL) OR " +
                "(change IN ('Added', 'Replaced') AND payload IS NOT NULL)");
            table.HasCheckConstraint("ck_vault_credential_versions_ssh_public_key",
                "(kind = 'SshKeyPair' AND ssh_public_key_payload IS NOT NULL AND change <> 'Removed') OR " +
                "(kind <> 'SshKeyPair' AND ssh_public_key_payload IS NULL)");
        });
        builder.HasKey(version => version.Id).HasName("pk_vault_credential_versions");
        builder.Property(version => version.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(version => version.Change).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<VaultAccount>().WithMany().HasForeignKey(version => version.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(version => new { version.AccountId, version.Kind, version.Revision })
            .IsUnique()
            .HasDatabaseName(RevisionIndex);
        builder.HasIndex(version => new { version.AccountId, version.Revision, version.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_vault_credential_versions_history");
    }
}

internal sealed class VaultWriteReceiptConfiguration : IEntityTypeConfiguration<VaultWriteReceipt>
{
    public void Configure(EntityTypeBuilder<VaultWriteReceipt> builder)
    {
        builder.ToTable("vault_write_receipts");
        builder.HasKey(receipt => receipt.Scope).HasName("pk_vault_write_receipts");
        builder.Property(receipt => receipt.Scope).HasMaxLength(64);
        builder.Property(receipt => receipt.Fingerprint).IsRequired();
        builder.HasOne<VaultAccount>().WithMany().HasForeignKey(receipt => receipt.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
