using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Memberships;

public interface IProjectMembershipService
{
    Task<IReadOnlyList<InvitationView>> InvitationsAsync(Guid userId, CancellationToken cancellationToken);
    Task RespondAsync(Guid userId, Guid invitationId, bool accept, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProjectMembershipView>> ListAsync(
        Guid productSpaceId,
        CancellationToken cancellationToken);

    Task<ProjectMembershipCommandResult> AddAsync(
        Guid actorUserId,
        Guid actorTenantId,
        Guid productSpaceId,
        string email,
        ProjectMembershipRole role,
        CancellationToken cancellationToken);

    Task<ProjectMembershipCommandResult> RevokeAsync(
        Guid actorUserId,
        Guid productSpaceId,
        Guid membershipId,
        CancellationToken cancellationToken);
}

public sealed record InvitationView(Guid Id, Guid ProductSpaceId, string ProductSpaceName, string ManagerName);

public sealed record ProjectMembershipView(
    Guid Id,
    Guid ProductSpaceId,
    Guid? UserId,
    string Email,
    string? DisplayName,
    ProjectMembershipRole Role,
    MembershipStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record ProjectMembershipCommandResult(
    ProjectMembershipCommandStatus Status,
    ProjectMembershipView? Membership);

public enum ProjectMembershipCommandStatus
{
    Success,
    NotFound,
    Duplicate,
}
