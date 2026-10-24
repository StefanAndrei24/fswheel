namespace FS.Wheel.Api.Contracts.Development;

public sealed record RealtimeProbeEvent(
    Guid EventId,
    string Message,
    DateTimeOffset SentAtUtc);
