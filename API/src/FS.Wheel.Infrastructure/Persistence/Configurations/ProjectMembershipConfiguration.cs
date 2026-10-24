using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class ProjectMembershipConfiguration
    : IEntityTypeConfiguration<ProjectMembership>
{
    private const string CurrentStatusesFilter =
        "[Status] IN (0, 1)";

    public void Configure(EntityTypeBuilder<ProjectMembership> builder)
    {
        builder.ToTable(
            "ProjectMemberships",
            table =>
            {
                table.HasCheckConstraint(
                    "CK_ProjectMemberships_Role",
                    "[Role] BETWEEN 0 AND 1");
                table.HasCheckConstraint(
                    "CK_ProjectMemberships_Status",
                    "[Status] BETWEEN 0 AND 3");
                table.HasCheckConstraint(
                    "CK_ProjectMemberships_PendingHasEmail",
                    "[Status] <> 0 OR [NormalizedInvitedEmail] IS NOT NULL");
                table.HasCheckConstraint(
                    "CK_ProjectMemberships_ActiveHasUser",
                    "[Status] <> 1 OR [UserId] IS NOT NULL");
            });
        builder.HasKey(membership => membership.Id);
        builder.Property(membership => membership.RowVersion).IsRowVersion();
        builder.Property(membership => membership.Id).ValueGeneratedNever();
        builder.Property(membership => membership.InvitedEmail)
            .HasMaxLength(320)
            .IsUnicode();
        builder.Property(membership => membership.NormalizedInvitedEmail)
            .HasMaxLength(320)
            .IsUnicode();
        builder.Property(membership => membership.Role).HasConversion<int>();
        builder.Property(membership => membership.Status).HasConversion<int>();
        builder.Property(membership => membership.CreatedAtUtc).HasPrecision(3);
        builder.Property(membership => membership.UpdatedAtUtc).HasPrecision(3);
        builder.HasOne<ProductSpace>()
            .WithMany()
            .HasForeignKey(membership => membership.ProductSpaceId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(membership => membership.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(membership => new
        {
            membership.ProductSpaceId,
            membership.UserId,
        })
            .IsUnique()
            .HasFilter($"{CurrentStatusesFilter} AND [UserId] IS NOT NULL")
            .HasDatabaseName("UX_ProjectMemberships_CurrentUser");
        builder.HasIndex(membership => new
        {
            membership.ProductSpaceId,
            membership.NormalizedInvitedEmail,
        })
            .IsUnique()
            .HasFilter(
                $"{CurrentStatusesFilter} AND [NormalizedInvitedEmail] IS NOT NULL")
            .HasDatabaseName("UX_ProjectMemberships_CurrentInvitedEmail");
    }
}
