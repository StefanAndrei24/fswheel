namespace FS.Wheel.Core.Domain;

public sealed class ProjectMembership
{
    private ProjectMembership()
    {
    }

    public ProjectMembership(
        Guid id,
        Guid productSpaceId,
        Guid? userId,
        string? invitedEmail,
        string? normalizedInvitedEmail,
        ProjectMembershipRole role,
        MembershipStatus status,
        DateTimeOffset createdAtUtc)
    {
        Id = DomainGuard.NotEmpty(id, nameof(id));
        ProductSpaceId = DomainGuard.NotEmpty(productSpaceId, nameof(productSpaceId));
        UserId = userId is null ? null : DomainGuard.NotEmpty(userId.Value, nameof(userId));
        InvitedEmail = DomainGuard.Optional(invitedEmail, 320, nameof(invitedEmail));
        NormalizedInvitedEmail = DomainGuard.Optional(
            normalizedInvitedEmail,
            320,
            nameof(normalizedInvitedEmail));
        Role = role;
        Status = status;
        CreatedAtUtc = DomainGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        UpdatedAtUtc = CreatedAtUtc;

        if (!Enum.IsDefined(role) || !Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(
                nameof(role),
                "Membership role and status must be defined values.");
        }

        if (status == MembershipStatus.Pending &&
            string.IsNullOrWhiteSpace(NormalizedInvitedEmail))
        {
            throw new ArgumentException(
                "A pending membership requires a normalized invitation email.",
                nameof(normalizedInvitedEmail));
        }

        if (status == MembershipStatus.Active && UserId is null)
        {
            throw new ArgumentException(
                "An active membership requires a user.",
                nameof(userId));
        }
    }

    public Guid Id { get; private set; }

    public Guid ProductSpaceId { get; private set; }

    public Guid? UserId { get; private set; }

    public string? InvitedEmail { get; private set; }

    public string? NormalizedInvitedEmail { get; private set; }

    public ProjectMembershipRole Role { get; private set; }

    public MembershipStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public void Decline(DateTimeOffset now)
    {
        if (Status != MembershipStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending invitation can be declined.");
        }
        Status = MembershipStatus.Declined;
        UpdatedAtUtc = DomainGuard.Utc(now, nameof(now));
    }

    public void Activate(Guid userId, DateTimeOffset updatedAtUtc)
    {
        if (Status != MembershipStatus.Pending)
        {
            throw new InvalidOperationException(
                "Only a pending membership can be activated.");
        }

        UserId = DomainGuard.NotEmpty(userId, nameof(userId));
        Status = MembershipStatus.Active;
        UpdatedAtUtc = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
    }

    public bool ChangeRole(
        ProjectMembershipRole role,
        DateTimeOffset updatedAtUtc)
    {
        if (Status == MembershipStatus.Revoked)
        {
            throw new InvalidOperationException(
                "A revoked membership cannot change role.");
        }

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role));
        }

        if (Role == role)
        {
            return false;
        }

        Role = role;
        UpdatedAtUtc = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
        return true;
    }

    public bool Revoke(DateTimeOffset updatedAtUtc)
    {
        if (Status == MembershipStatus.Revoked)
        {
            return false;
        }

        Status = MembershipStatus.Revoked;
        UpdatedAtUtc = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
        return true;
    }
}
