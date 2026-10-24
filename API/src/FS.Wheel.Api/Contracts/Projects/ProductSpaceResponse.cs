namespace FS.Wheel.Api.Contracts.Projects;

public sealed record ProductSpaceResponse(
    Guid Id,
    string Name,
    string Slug,
    bool IsArchived,
    bool CanManage,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string ETag,
    string? ManagerName = null);

public sealed record ProductSpaceCollectionResponse(
    IReadOnlyList<ProductSpaceResponse> Items,
    bool CanCreate);
