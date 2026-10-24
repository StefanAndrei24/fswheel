using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class ReleaseRoundConfiguration : IEntityTypeConfiguration<ReleaseRound>
{
    public void Configure(EntityTypeBuilder<ReleaseRound> builder)
    {
        builder.ToTable(
            "ReleaseRounds",
            table =>
            {
                table.HasCheckConstraint(
                    "CK_ReleaseRounds_Status",
                    "[Status] BETWEEN 0 AND 5");
                table.HasCheckConstraint(
                    "CK_ReleaseRounds_Sequence",
                    "[Sequence] > 0");
                table.HasCheckConstraint(
                    "CK_ReleaseRounds_StateVersion",
                    "[StateVersion] > 0");
                table.HasCheckConstraint(
                    "CK_ReleaseRounds_RequiredLetter",
                    "LEN([RequiredLetter]) = 1 AND [RequiredLetter] COLLATE Latin1_General_100_BIN2 >= 'A' AND [RequiredLetter] COLLATE Latin1_General_100_BIN2 <= 'Z'");
                table.HasCheckConstraint(
                    "CK_ReleaseRounds_SpinDurationMs",
                    $"[SpinDurationMs] BETWEEN {ReleaseRound.MinimumSpinDurationMs} AND {ReleaseRound.MaximumSpinDurationMs}");
            });
        builder.HasKey(round => round.Id);
        builder.Property(round => round.Id).ValueGeneratedNever();
        builder.Property(round => round.RequiredLetter)
            .HasConversion<string>()
            .HasColumnType("char(1)")
            .IsUnicode(false);
        builder.Property(round => round.Prompt).HasMaxLength(500).IsUnicode();
        builder.Property(round => round.Status).HasConversion<int>();
        builder.Property(round => round.StateVersion).HasDefaultValue(1L);
        builder.Property(round => round.DeadlineAtUtc).HasPrecision(3);
        builder.Property(round => round.OpenedAtUtc).HasPrecision(3);
        builder.Property(round => round.LockedAtUtc).HasPrecision(3);
        builder.Property(round => round.StartedAtUtc).HasPrecision(3);
        builder.Property(round => round.SpinEndsAtUtc).HasPrecision(3);
        builder.Property(round => round.CompletedAtUtc).HasPrecision(3);
        builder.Property(round => round.CancelledAtUtc).HasPrecision(3);
        builder.Property(round => round.CreatedAtUtc).HasPrecision(3);
        builder.Property(round => round.UpdatedAtUtc).HasPrecision(3);
        builder.Property(round => round.RowVersion).IsRowVersion();
        builder.HasOne<ProductSpace>()
            .WithMany()
            .HasForeignKey(round => round.ProductSpaceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Submission>()
            .WithMany()
            .HasForeignKey(round => round.SelectedSubmissionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(round => new { round.ProductSpaceId, round.Sequence })
            .IsUnique()
            .HasDatabaseName("UX_ReleaseRounds_ProductSpaceId_Sequence");
        builder.HasIndex(round => round.ProductSpaceId)
            .IsUnique()
            .HasFilter("[Status] >= 0 AND [Status] <= 3")
            .HasDatabaseName("UX_ReleaseRounds_OneActivePerProductSpace");
    }
}
