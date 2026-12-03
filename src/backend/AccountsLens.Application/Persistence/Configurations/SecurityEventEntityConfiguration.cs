using AccountsLens.Application.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccountsLens.Application.Persistence.Configurations;

public class SecurityEventEntityConfiguration : IEntityTypeConfiguration<SecurityEventEntity>
{
    public void Configure(EntityTypeBuilder<SecurityEventEntity> builder)
    {
        builder.ToTable("security_events");

        builder.HasKey(e => e.Id);
        // Id 由实体生成（UUIDv7），数据库不生成值。
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.OccurredAt).IsRequired();
        builder.HasIndex(e => e.OccurredAt);

        builder.Property(e => e.EventType).IsRequired().HasMaxLength(128);
        builder.Property(e => e.Result).IsRequired().HasMaxLength(32);
        builder.Property(e => e.ActorRole).IsRequired().HasMaxLength(32);
        builder.Property(e => e.Details).HasMaxLength(4000);
    }
}