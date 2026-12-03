using AccountsLens.Application.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccountsLens.Application.Persistence.Configurations;

public class AuditLogEntityConfiguration : IEntityTypeConfiguration<AuditLogEntity>
{
    public void Configure(EntityTypeBuilder<AuditLogEntity> builder)
    {
        builder.ToTable("audit_logs");

        builder.HasKey(e => e.Id);
        // Id 由实体生成（UUIDv7），数据库不生成值。
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.OccurredAt).IsRequired();
        builder.HasIndex(e => e.OccurredAt);

        builder.Property(e => e.Action).IsRequired().HasMaxLength(128);
        builder.Property(e => e.ResourceType).IsRequired().HasMaxLength(128);
        builder.Property(e => e.ResourceId).HasMaxLength(256);
        builder.Property(e => e.Result).IsRequired().HasMaxLength(32);
        builder.Property(e => e.ActorRole).IsRequired().HasMaxLength(32);
        builder.Property(e => e.Details).HasMaxLength(4000);
    }
}