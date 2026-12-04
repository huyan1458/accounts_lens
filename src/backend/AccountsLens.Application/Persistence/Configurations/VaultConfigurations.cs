using AccountsLens.Application.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccountsLens.Application.Persistence.Configurations;

internal sealed class VaultAccountConfiguration : IEntityTypeConfiguration<VaultAccount>
{
    public void Configure(EntityTypeBuilder<VaultAccount> builder)
    {
        builder.ToTable("vault_accounts");
        builder.HasKey(account => account.Id).HasName("pk_vault_accounts");
        builder.Property(account => account.Provider).HasMaxLength(48).IsRequired();
        builder.Property(account => account.DisplayName).HasMaxLength(120).IsRequired();
        builder.Property(account => account.MaskedLoginName).HasMaxLength(16).IsRequired();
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
        builder.ToTable("vault_credential_versions", table => table.HasCheckConstraint(
            "ck_vault_credential_versions_payload",
            "(change = 'Removed' AND key_id IS NULL AND payload IS NULL) OR " +
            "(change IN ('Added', 'Replaced') AND key_id IS NOT NULL AND payload IS NOT NULL)"));
        builder.HasKey(version => version.Id).HasName("pk_vault_credential_versions");
        builder.Property(version => version.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(version => version.Change).HasConversion<string>().HasMaxLength(16);
        builder.Property(version => version.KeyId).HasMaxLength(64);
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
        builder.Property(receipt => receipt.KeyId).HasMaxLength(64).IsRequired();
        builder.Property(receipt => receipt.Fingerprint).IsRequired();
        builder.HasOne<VaultAccount>().WithMany().HasForeignKey(receipt => receipt.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
