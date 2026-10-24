using FS.Wheel.Core.Rounds;

namespace FS.Wheel.Core.Draws;

public interface IRandomSelector
{
    int SelectIndex(int candidateCount);
}

public interface IDrawService
{
    Task<DrawCommandResult> StartAsync(
        Guid actorUserId,
        Guid roundId,
        string idempotencyKey,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken);

    Task<bool> CompleteIfDueAsync(
        Guid roundId,
        CancellationToken cancellationToken);

    Task<int> CompleteAllDueAsync(CancellationToken cancellationToken);
}

public sealed record DrawCommandResult(
    DrawCommandStatus Status,
    ReleaseRoundView? Round,
    bool IsReplay);

public enum DrawCommandStatus
{
    Success,
    NotFound,
    InvalidState,
    InsufficientCandidates,
    Conflict,
    IdempotencyMismatch,
    IdempotencyInProgress,
}
