using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable(
            "AuditEvents",
            table => table.HasCheckConstraint(
                "CK_AuditEvents_MetadataJson",
                "[MetadataJson] IS NULL OR ISJSON([MetadataJson]) = 1"));
        builder.HasKey(auditEvent => auditEvent.Id);
        builder.Property(auditEvent => auditEvent.Id).ValueGeneratedNever();
        builder.Property(auditEvent => auditEvent.Action)
            .HasMaxLength(100)
            .IsUnicode(false);
        builder.Property(auditEvent => auditEvent.MetadataJson)
            .HasMaxLength(4000)
            .IsUnicode();
        builder.Property(auditEvent => auditEvent.OccurredAtUtc).HasPrecision(3);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductSpace>()
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.ProductSpaceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReleaseRound>()
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.RoundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(auditEvent => new
        {
            auditEvent.ProductSpaceId,
            auditEvent.OccurredAtUtc,
        })
            .HasDatabaseName("IX_AuditEvents_ProductSpaceId_OccurredAtUtc");
    }
}
