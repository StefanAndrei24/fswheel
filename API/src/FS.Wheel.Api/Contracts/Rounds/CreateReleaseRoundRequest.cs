namespace FS.Wheel.Api.Contracts.Rounds;

public sealed record CreateReleaseRoundRequest(
    string? RequiredLetter,
    string? Prompt,
    int? SpinDurationMs,
    DateTimeOffset? DeadlineAtUtc);
