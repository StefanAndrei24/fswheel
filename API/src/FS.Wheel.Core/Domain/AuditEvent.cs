namespace FS.Wheel.Core.Domain;

public sealed class AuditEvent
{
    private AuditEvent()
    {
    }

    public AuditEvent(
        Guid id,
        Guid? actorUserId,
        Guid? productSpaceId,
        Guid? roundId,
        string action,
        string? metadataJson,
        DateTimeOffset occurredAtUtc)
    {
        Id = DomainGuard.NotEmpty(id, nameof(id));
        ActorUserId = actorUserId is null
            ? null
            : DomainGuard.NotEmpty(actorUserId.Value, nameof(actorUserId));
        ProductSpaceId = productSpaceId is null
            ? null
            : DomainGuard.NotEmpty(productSpaceId.Value, nameof(productSpaceId));
        RoundId = roundId is null
            ? null
            : DomainGuard.NotEmpty(roundId.Value, nameof(roundId));
        Action = DomainGuard.Required(action, 100, nameof(action));
        MetadataJson = DomainGuard.Optional(metadataJson, 4000, nameof(metadataJson));
        OccurredAtUtc = DomainGuard.Utc(occurredAtUtc, nameof(occurredAtUtc));
    }

    public Guid Id { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public Guid? ProductSpaceId { get; private set; }

    public Guid? RoundId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string? MetadataJson { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }
}
