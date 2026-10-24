using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class DrawAuditConfiguration : IEntityTypeConfiguration<DrawAudit>
{
    public void Configure(EntityTypeBuilder<DrawAudit> builder)
    {
        builder.ToTable(
            "DrawAudits",
            table =>
            {
                table.HasCheckConstraint(
                    "CK_DrawAudits_CandidateCount",
                    "[CandidateCount] >= 2");
                table.HasCheckConstraint(
                    "CK_DrawAudits_SelectionIndex",
                    "[SelectionIndex] >= 0 AND [SelectionIndex] < [CandidateCount]");
            });
        builder.HasKey(drawAudit => drawAudit.RoundId);
        builder.Property(drawAudit => drawAudit.RoundId).ValueGeneratedNever();
        builder.Property(drawAudit => drawAudit.AlgorithmVersion)
            .HasMaxLength(64)
            .IsUnicode(false);
        builder.Property(drawAudit => drawAudit.CandidateSetHash)
            .HasMaxLength(128)
            .IsUnicode(false);
        builder.Property(drawAudit => drawAudit.CreatedAtUtc).HasPrecision(3);
        builder.HasOne<ReleaseRound>()
            .WithOne()
            .HasForeignKey<DrawAudit>(drawAudit => drawAudit.RoundId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
