using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Projects;

public interface IProductSpaceService
{
    Task<ProductSpaceList> ListAsync(
        Guid actorUserId,
        SystemRole actorRole,
        CancellationToken cancellationToken);

    Task<ProductSpaceView?> GetAsync(
        Guid actorUserId,
        SystemRole actorRole,
        Guid productSpaceId,
        CancellationToken cancellationToken);

    Task<ProductSpaceView> CreateAsync(
        Guid actorUserId,
        SystemRole actorRole,
        string name,
        CancellationToken cancellationToken);

    Task<ProductSpaceUpdateResult> UpdateAsync(
        Guid actorUserId,
        SystemRole actorRole,
        Guid productSpaceId,
        ProductSpaceUpdate update,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken);
}

public sealed record ProductSpaceList(
    IReadOnlyList<ProductSpaceView> Items,
    bool CanCreate);

public sealed record ProductSpaceView(
    Guid Id,
    string Name,
    string Slug,
    bool IsArchived,
    bool CanManage,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    byte[] RowVersion,
    string? ManagerName = null);

public sealed record ProductSpaceUpdate(string? Name, bool Archive);

public sealed record ProductSpaceUpdateResult(
    ProductSpaceUpdateStatus Status,
    ProductSpaceView? ProductSpace);

public enum ProductSpaceUpdateStatus
{
    Updated,
    NotFound,
    Conflict,
}

public sealed class ProductSpaceAuthorizationException : Exception
{
    public ProductSpaceAuthorizationException(string message)
        : base(message)
    {
    }
}
