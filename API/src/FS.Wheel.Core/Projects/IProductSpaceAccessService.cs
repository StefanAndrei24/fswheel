using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Projects;

public interface IProductSpaceAccessService
{
    Task<bool> CanReadAsync(
        Guid actorUserId,
        SystemRole actorRole,
        Guid productSpaceId,
        CancellationToken cancellationToken);

    Task<bool> CanManageAsync(
        Guid actorUserId,
        SystemRole actorRole,
        Guid productSpaceId,
        CancellationToken cancellationToken);
}
