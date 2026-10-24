using FS.Wheel.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Persistence;

public sealed class WheelDbContext(DbContextOptions<WheelDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<ProductSpace> ProductSpaces => Set<ProductSpace>();

    public DbSet<ProjectMembership> ProjectMemberships => Set<ProjectMembership>();

    public DbSet<ReleaseRound> ReleaseRounds => Set<ReleaseRound>();

    public DbSet<Submission> Submissions => Set<Submission>();

    public DbSet<DrawAudit> DrawAudits => Set<DrawAudit>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InfrastructureAssembly).Assembly);
    }
}
