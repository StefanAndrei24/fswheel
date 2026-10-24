using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FS.Wheel.Infrastructure.Persistence.Configurations;

internal sealed class IdempotencyRecordConfiguration
    : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable(
            "IdempotencyRecords",
            table => table.HasCheckConstraint(
                "CK_IdempotencyRecords_Status",
                "[Status] BETWEEN 0 AND 2"));
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).ValueGeneratedNever();
        builder.Property(record => record.Operation)
            .HasMaxLength(100)
            .IsUnicode(false);
        builder.Property(record => record.Key)
            .HasMaxLength(200)
            .IsUnicode(false);
        builder.Property(record => record.RequestHash)
            .HasMaxLength(128)
            .IsUnicode(false);
        builder.Property(record => record.Status).HasConversion<int>();
        builder.Property(record => record.ResponseBody).IsUnicode();
        builder.Property(record => record.CreatedAtUtc).HasPrecision(3);
        builder.Property(record => record.CompletedAtUtc).HasPrecision(3);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(record => record.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(record => new
        {
            record.ActorUserId,
            record.Operation,
            record.Key,
        })
            .IsUnique()
            .HasDatabaseName("UX_IdempotencyRecords_Actor_Operation_Key");
    }
}
