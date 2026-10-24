using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable(
            "Users",
            table => table.HasCheckConstraint(
                "CK_Users_Role",
                "[Role] BETWEEN 0 AND 2"));
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).ValueGeneratedNever();
        builder.Property(user => user.Email).HasMaxLength(320).IsUnicode();
        builder.Property(user => user.NormalizedEmail).HasMaxLength(320).IsUnicode();
        builder.Property(user => user.DisplayName).HasMaxLength(200).IsUnicode();
        builder.Property(user => user.Role).HasConversion<int>();
        builder.Ignore(user => user.RoleName);
        builder.Property(user => user.PasswordHash).HasMaxLength(512).IsUnicode(false);
        builder.Property(user => user.SecurityVersion).IsConcurrencyToken();
        builder.HasIndex(user => user.NormalizedEmail).IsUnique()
            .HasFilter("[PasswordHash] IS NOT NULL").HasDatabaseName("UX_Users_LoginEmail");
        builder.HasIndex(user => user.Role).IsUnique()
            .HasFilter("[Role] = 1 AND [PasswordHash] IS NOT NULL").HasDatabaseName("UX_Users_Administrator");
        builder.Property(user => user.CreatedAtUtc).HasPrecision(3);
        builder.Property(user => user.UpdatedAtUtc).HasPrecision(3);
        builder.HasIndex(user => new { user.TenantId, user.EntraObjectId })
            .IsUnique()
            .HasDatabaseName("UX_Users_TenantId_EntraObjectId");
        builder.HasIndex(user => new { user.TenantId, user.NormalizedEmail })
            .HasDatabaseName("IX_Users_TenantId_NormalizedEmail");
    }
}
