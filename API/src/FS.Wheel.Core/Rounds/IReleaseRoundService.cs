using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Rounds;

public interface IReleaseRoundService
{
    Task<RoundOverview?> GetOverviewAsync(
        Guid productSpaceId,
        CancellationToken cancellationToken);

    Task<ReleaseRoundView?> GetStateAsync(
        Guid roundId,
        CancellationToken cancellationToken);

    Task<Guid?> FindProductSpaceIdAsync(
        Guid roundId,
        CancellationToken cancellationToken);

    Task<ReleaseRoundCommandResult> CreateAsync(
        Guid actorUserId,
        Guid productSpaceId,
        ReleaseRoundConfiguration configuration,
        CancellationToken cancellationToken);

    Task<ReleaseRoundCommandResult> UpdateAsync(
        Guid actorUserId,
        Guid roundId,
        ReleaseRoundConfiguration configuration,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken);

    Task<ReleaseRoundCommandResult> TransitionAsync(
        Guid actorUserId,
        Guid roundId,
        ReleaseRoundTransition transition,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken);
}

public sealed record RoundOverview(
    ReleaseRoundView? ActiveRound,
    char? SuggestedLetter);

public sealed record ReleaseRoundConfiguration(
    char RequiredLetter,
    string? Prompt,
    int SpinDurationMs,
    DateTimeOffset? DeadlineAtUtc);

public sealed record ReleaseRoundView(
    Guid Id,
    Guid ProductSpaceId,
    int Sequence,
    char RequiredLetter,
    string? Prompt,
    RoundStatus Status,
    long StateVersion,
    int SpinDurationMs,
    DateTimeOffset? DeadlineAtUtc,
    DateTimeOffset? OpenedAtUtc,
    DateTimeOffset? LockedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? SpinEndsAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? CancelledAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int CandidateCount,
    string? WinningName,
    byte[] RowVersion);

public sealed record ReleaseRoundCommandResult(
    ReleaseRoundCommandStatus Status,
    ReleaseRoundView? Round);

public enum ReleaseRoundCommandStatus
{
    Success,
    NotFound,
    ActiveRoundExists,
    InvalidState,
    Conflict,
}

public enum ReleaseRoundTransition
{
    Open,
    Lock,
    Cancel,
}
