using AccountsLens.Application.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccountsLens.Application.Persistence.Configurations;

public class UserEntityConfiguration : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(EntityTypeBuilder<UserEntity> builder)
    {
        builder.ToTable("users");

        builder.HasKey(e => e.Id);
        // Id 由实体生成（UUIDv7），数据库不生成值。
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Email).IsRequired().HasMaxLength(256);
        builder.HasIndex(e => e.Email).IsUnique();

        builder.Property(e => e.DisplayName).IsRequired().HasMaxLength(128);
        // Reject a password change if another request replaced the hash after verification.
        builder.Property(e => e.PasswordHash).IsRequired().HasMaxLength(512).IsConcurrencyToken();

        builder.Property(e => e.LoginTotpBindingId).IsConcurrencyToken();
        builder.Property(e => e.LoginTotpLastStep).IsConcurrencyToken();

        // 枚举以成员名字符串持久化，避免成员顺序调整破坏历史数据。
        builder.Property(e => e.Role)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();
    }
}
