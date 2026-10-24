namespace FS.Wheel.Api.Contracts.Rounds;

public sealed record UpdateReleaseRoundRequest(
    string? RequiredLetter,
    string? Prompt,
    int? SpinDurationMs,
    DateTimeOffset? DeadlineAtUtc);
