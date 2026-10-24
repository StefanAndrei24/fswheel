using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class ProductSpaceConfiguration : IEntityTypeConfiguration<ProductSpace>
{
    public void Configure(EntityTypeBuilder<ProductSpace> builder)
    {
        builder.ToTable("ProductSpaces");
        builder.HasKey(productSpace => productSpace.Id);
        builder.HasOne<User>().WithMany().HasForeignKey(space => space.CreatorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(productSpace => productSpace.Id).ValueGeneratedNever();
        builder.Property(productSpace => productSpace.Name).HasMaxLength(120).IsUnicode();
        builder.Property(productSpace => productSpace.Slug)
            .HasMaxLength(80)
            .IsUnicode(false);
        builder.Property(productSpace => productSpace.CreatedAtUtc).HasPrecision(3);
        builder.Property(productSpace => productSpace.UpdatedAtUtc).HasPrecision(3);
        builder.Property(productSpace => productSpace.RowVersion).IsRowVersion();
        builder.HasIndex(productSpace => productSpace.Slug)
            .IsUnique()
            .HasDatabaseName("UX_ProductSpaces_Slug");
    }
}
