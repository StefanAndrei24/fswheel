namespace FS.Wheel.Core.Domain;

public sealed class IdempotencyRecord
{
    private IdempotencyRecord()
    {
    }

    public IdempotencyRecord(
        Guid id,
        Guid actorUserId,
        string operation,
        string key,
        string requestHash,
        DateTimeOffset createdAtUtc)
    {
        Id = DomainGuard.NotEmpty(id, nameof(id));
        ActorUserId = DomainGuard.NotEmpty(actorUserId, nameof(actorUserId));
        Operation = DomainGuard.Required(operation, 100, nameof(operation));
        Key = DomainGuard.Required(key, 200, nameof(key));
        RequestHash = DomainGuard.Required(requestHash, 128, nameof(requestHash));
        Status = IdempotencyStatus.Processing;
        CreatedAtUtc = DomainGuard.Utc(createdAtUtc, nameof(createdAtUtc));
    }

    public Guid Id { get; private set; }

    public Guid ActorUserId { get; private set; }

    public string Operation { get; private set; } = string.Empty;

    public string Key { get; private set; } = string.Empty;

    public string RequestHash { get; private set; } = string.Empty;

    public IdempotencyStatus Status { get; private set; }

    public int? ResponseStatusCode { get; private set; }

    public string? ResponseBody { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public void Complete(
        int responseStatusCode,
        string responseBody,
        DateTimeOffset completedAtUtc)
    {
        if (Status != IdempotencyStatus.Processing)
        {
            throw new InvalidOperationException(
                "Only a processing idempotency record can be completed.");
        }
        if (responseStatusCode is < 200 or > 599)
        {
            throw new ArgumentOutOfRangeException(nameof(responseStatusCode));
        }

        ResponseStatusCode = responseStatusCode;
        ResponseBody = DomainGuard.Required(
            responseBody,
            1_000_000,
            nameof(responseBody));
        Status = IdempotencyStatus.Completed;
        CompletedAtUtc = DomainGuard.Utc(completedAtUtc, nameof(completedAtUtc));
    }
}
