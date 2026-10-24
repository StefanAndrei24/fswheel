using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Projects;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Projects;

internal sealed class ProductSpaceAccessService(WheelDbContext db) : IProductSpaceAccessService
{
    public Task<bool> CanReadAsync(Guid actorUserId, SystemRole actorRole, Guid productSpaceId, CancellationToken cancellationToken) =>
        db.ProductSpaces.AnyAsync(space => space.Id == productSpaceId &&
            (actorRole == SystemRole.SystemAdmin
             || (actorRole == SystemRole.Manager && space.CreatorUserId == actorUserId)
             || (actorRole == SystemRole.User && db.ProjectMemberships.Any(member => member.ProductSpaceId == space.Id
                 && member.UserId == actorUserId && member.Status == MembershipStatus.Active))), cancellationToken);

    public Task<bool> CanManageAsync(Guid actorUserId, SystemRole actorRole, Guid productSpaceId, CancellationToken cancellationToken) =>
        db.ProductSpaces.AnyAsync(space => space.Id == productSpaceId && (actorRole == SystemRole.SystemAdmin
            || (actorRole == SystemRole.Manager && space.CreatorUserId == actorUserId)), cancellationToken);
}
