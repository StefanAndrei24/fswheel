using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> builder)
    {
        builder.ToTable("Submissions");
        builder.HasKey(submission => submission.Id);
        builder.Property(submission => submission.Id).ValueGeneratedNever();
        builder.Property(submission => submission.ProposedName)
            .HasMaxLength(200)
            .IsUnicode();
        builder.Property(submission => submission.NormalizedName)
            .HasMaxLength(200)
            .IsUnicode();
        builder.Property(submission => submission.CreatedAtUtc).HasPrecision(3);
        builder.Property(submission => submission.UpdatedAtUtc).HasPrecision(3);
        builder.Property(submission => submission.DeletedAtUtc).HasPrecision(3);
        builder.HasOne<ReleaseRound>()
            .WithMany()
            .HasForeignKey(submission => submission.RoundId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(submission => submission.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(submission => new { submission.RoundId, submission.UserId })
            .IsUnique()
            .HasFilter("[DeletedAtUtc] IS NULL")
            .HasDatabaseName("UX_Submissions_ActiveUser");
        builder.HasIndex(submission => new
        {
            submission.RoundId,
            submission.NormalizedName,
        })
            .IsUnique()
            .HasFilter("[DeletedAtUtc] IS NULL")
            .HasDatabaseName("UX_Submissions_ActiveNormalizedName");
    }
}
