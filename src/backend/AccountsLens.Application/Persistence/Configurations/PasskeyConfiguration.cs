using AccountsLens.Application.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccountsLens.Application.Persistence.Configurations;

internal sealed class PasskeyConfiguration : IEntityTypeConfiguration<Passkey>
{
    public void Configure(EntityTypeBuilder<Passkey> builder)
    {
        builder.ToTable("passkeys");
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(64);
        builder.Property(x => x.SignCount).IsConcurrencyToken();
        builder.HasIndex(x => x.CredentialId).IsUnique();
        builder.HasOne<UserEntity>().WithMany().HasForeignKey(x => x.UserId);
    }
}
