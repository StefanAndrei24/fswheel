namespace FS.Wheel.Core.Domain;

public sealed class Submission
{
    private Submission()
    {
    }

    public Submission(
        Guid id,
        Guid roundId,
        Guid userId,
        string proposedName,
        string normalizedName,
        DateTimeOffset createdAtUtc)
    {
        Id = DomainGuard.NotEmpty(id, nameof(id));
        RoundId = DomainGuard.NotEmpty(roundId, nameof(roundId));
        UserId = DomainGuard.NotEmpty(userId, nameof(userId));
        ProposedName = DomainGuard.Required(proposedName, 200, nameof(proposedName));
        NormalizedName = DomainGuard.Required(normalizedName, 200, nameof(normalizedName));
        CreatedAtUtc = DomainGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid RoundId { get; private set; }

    public Guid UserId { get; private set; }

    public string ProposedName { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public DateTimeOffset? DeletedAtUtc { get; private set; }

    public bool ChangeName(
        string proposedName,
        string normalizedName,
        DateTimeOffset updatedAtUtc)
    {
        if (DeletedAtUtc is not null)
        {
            throw new InvalidOperationException("A deleted submission cannot be changed.");
        }

        var validatedProposedName = DomainGuard.Required(
            proposedName,
            200,
            nameof(proposedName));
        var validatedNormalizedName = DomainGuard.Required(
            normalizedName,
            200,
            nameof(normalizedName));
        if (ProposedName.Equals(validatedProposedName, StringComparison.Ordinal)
            && NormalizedName.Equals(validatedNormalizedName, StringComparison.Ordinal))
        {
            return false;
        }

        ProposedName = validatedProposedName;
        NormalizedName = validatedNormalizedName;
        UpdatedAtUtc = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
        return true;
    }

    public bool Delete(DateTimeOffset deletedAtUtc)
    {
        if (DeletedAtUtc is not null)
        {
            return false;
        }

        DeletedAtUtc = DomainGuard.Utc(deletedAtUtc, nameof(deletedAtUtc));
        UpdatedAtUtc = DeletedAtUtc.Value;
        return true;
    }
}
