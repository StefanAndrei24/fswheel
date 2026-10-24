namespace FS.Wheel.Api.Contracts.Memberships;

public sealed record ProjectMembershipResponse(
    Guid Id,
    Guid ProductSpaceId,
    Guid? UserId,
    string Email,
    string? DisplayName,
    string Role,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record ProjectMembershipCollectionResponse(
    IReadOnlyList<ProjectMembershipResponse> Items);
