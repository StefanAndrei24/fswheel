using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Memberships;

public interface IMembershipChangePublisher
{
    Task PublishAsync(
        MembershipChanged notification,
        CancellationToken cancellationToken);
}

public sealed record MembershipChanged(
    Guid ProductSpaceId,
    Guid MembershipId,
    MembershipChangeKind Change,
    ProjectMembershipRole Role,
    MembershipStatus Status,
    DateTimeOffset OccurredAtUtc);

public enum MembershipChangeKind
{
    Added,
    RoleChanged,
    Revoked,
}
