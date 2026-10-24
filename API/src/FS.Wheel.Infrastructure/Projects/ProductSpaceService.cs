using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Projects;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Projects;

internal sealed class ProductSpaceService(
    WheelDbContext dbContext,
    TimeProvider timeProvider) : IProductSpaceService
{
    public async Task<ProductSpaceList> ListAsync(
        Guid actorUserId,
        SystemRole actorRole,
        CancellationToken cancellationToken)
    {
        var isSystemAdmin = actorRole == SystemRole.SystemAdmin;
        var query = dbContext.ProductSpaces.AsNoTracking();
        if (!isSystemAdmin)
        {
            query = query.Where(space => actorRole == SystemRole.Manager
                ? space.CreatorUserId == actorUserId
                : dbContext.ProjectMemberships.Any(member => member.ProductSpaceId == space.Id
                    && member.UserId == actorUserId && member.Status == MembershipStatus.Active));
        }

        var items = await query
            .OrderBy(productSpace => productSpace.IsArchived)
            .ThenBy(productSpace => productSpace.Name)
            .Select(productSpace => new ProductSpaceView(
                productSpace.Id,
                productSpace.Name,
                productSpace.Slug,
                productSpace.IsArchived,
                isSystemAdmin || (actorRole == SystemRole.Manager && productSpace.CreatorUserId == actorUserId),
                productSpace.CreatedAtUtc,
                productSpace.UpdatedAtUtc,
                productSpace.RowVersion,
                dbContext.Users.Where(user => user.Id == productSpace.CreatorUserId).Select(user => user.DisplayName).FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return new ProductSpaceList(items, isSystemAdmin || actorRole == SystemRole.Manager);
    }

    public async Task<ProductSpaceView?> GetAsync(
        Guid actorUserId,
        SystemRole actorRole,
        Guid productSpaceId,
        CancellationToken cancellationToken)
    {
        var isSystemAdmin = actorRole == SystemRole.SystemAdmin;
        return await dbContext.ProductSpaces
            .AsNoTracking()
            .Where(productSpace => productSpace.Id == productSpaceId)
            .Select(productSpace => new ProductSpaceView(
                productSpace.Id,
                productSpace.Name,
                productSpace.Slug,
                productSpace.IsArchived,
                isSystemAdmin || (actorRole == SystemRole.Manager && productSpace.CreatorUserId == actorUserId),
                productSpace.CreatedAtUtc,
                productSpace.UpdatedAtUtc,
                productSpace.RowVersion,
                dbContext.Users.Where(user => user.Id == productSpace.CreatorUserId).Select(user => user.DisplayName).FirstOrDefault()))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ProductSpaceView> CreateAsync(
        Guid actorUserId,
        SystemRole actorRole,
        string name,
        CancellationToken cancellationToken)
    {
        if (actorRole != SystemRole.SystemAdmin && actorRole != SystemRole.Manager)
        {
            throw new ProductSpaceAuthorizationException(
                "Only an administrator or manager can create a Product Space.");
        }

        var normalizedName = ProductSpaceNaming.NormalizeName(name);
        var slug = await CreateAvailableSlugAsync(normalizedName, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var productSpace = new ProductSpace(Guid.NewGuid(), normalizedName, slug, now, actorUserId);
        var auditEvent = new AuditEvent(
            Guid.NewGuid(),
            actorUserId,
            productSpace.Id,
            roundId: null,
            "project.created",
            metadataJson: null,
            now);
        dbContext.AddRange(productSpace, auditEvent);
        dbContext.ProjectMemberships.Add(new ProjectMembership(Guid.NewGuid(), productSpace.Id, actorUserId,
            null, null, ProjectMembershipRole.Manager, MembershipStatus.Active, now));
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToView(productSpace, canManage: true);
    }

    public async Task<ProductSpaceUpdateResult> UpdateAsync(
        Guid actorUserId,
        SystemRole actorRole,
        Guid productSpaceId,
        ProductSpaceUpdate update,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var query = dbContext.ProductSpaces.AsQueryable();
        if (actorRole != SystemRole.SystemAdmin)
        {
            query = query.Where(space => actorRole == SystemRole.Manager && space.CreatorUserId == actorUserId);
        }

        var productSpace = await query.SingleOrDefaultAsync(
            candidate => candidate.Id == productSpaceId,
            cancellationToken);
        if (productSpace is null)
        {
            return new ProductSpaceUpdateResult(ProductSpaceUpdateStatus.NotFound, null);
        }

        if (!productSpace.RowVersion.AsSpan().SequenceEqual(expectedRowVersion))
        {
            return new ProductSpaceUpdateResult(
                ProductSpaceUpdateStatus.Conflict,
                ToView(productSpace, canManage: true));
        }

        var now = timeProvider.GetUtcNow();
        var changed = false;
        if (update.Name is not null && productSpace.Rename(update.Name, now))
        {
            dbContext.AuditEvents.Add(CreateAudit(
                actorUserId,
                productSpaceId,
                "project.renamed",
                now));
            changed = true;
        }

        if (update.Archive && productSpace.Archive(now))
        {
            dbContext.AuditEvents.Add(CreateAudit(
                actorUserId,
                productSpaceId,
                "project.archived",
                now));
            changed = true;
        }

        if (!changed)
        {
            return new ProductSpaceUpdateResult(
                ProductSpaceUpdateStatus.Updated,
                ToView(productSpace, canManage: true));
        }

        dbContext.Entry(productSpace)
            .Property(candidate => candidate.RowVersion)
            .OriginalValue = expectedRowVersion;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new ProductSpaceUpdateResult(
                ProductSpaceUpdateStatus.Updated,
                ToView(productSpace, canManage: true));
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            var current = await dbContext.ProductSpaces
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == productSpaceId,
                    cancellationToken);
            return new ProductSpaceUpdateResult(
                ProductSpaceUpdateStatus.Conflict,
                current is null ? null : ToView(current, canManage: true));
        }
    }

    private async Task<string> CreateAvailableSlugAsync(
        string normalizedName,
        CancellationToken cancellationToken)
    {
        var baseSlug = ProductSpaceNaming.CreateSlugBase(normalizedName);
        var existingSlugs = await dbContext.ProductSpaces
            .AsNoTracking()
            .Where(productSpace => productSpace.Slug == baseSlug
                || productSpace.Slug.StartsWith(baseSlug + "-"))
            .Select(productSpace => productSpace.Slug)
            .ToListAsync(cancellationToken);
        var unavailable = existingSlugs.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!unavailable.Contains(baseSlug))
        {
            return baseSlug;
        }

        for (var suffix = 2; ; suffix++)
        {
            var suffixText = $"-{suffix}";
            var prefixLength = Math.Min(baseSlug.Length, 80 - suffixText.Length);
            var candidate = baseSlug[..prefixLength] + suffixText;
            if (!unavailable.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static AuditEvent CreateAudit(
        Guid actorUserId,
        Guid productSpaceId,
        string action,
        DateTimeOffset now)
    {
        return new AuditEvent(
            Guid.NewGuid(),
            actorUserId,
            productSpaceId,
            roundId: null,
            action,
            metadataJson: null,
            now);
    }

    private static ProductSpaceView ToView(ProductSpace productSpace, bool canManage)
    {
        return new ProductSpaceView(
            productSpace.Id,
            productSpace.Name,
            productSpace.Slug,
            productSpace.IsArchived,
            canManage,
            productSpace.CreatedAtUtc,
            productSpace.UpdatedAtUtc,
            productSpace.RowVersion);
    }
}
