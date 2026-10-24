namespace FS.Wheel.Api.Contracts.Rounds;

using FS.Wheel.Api.Contracts.Submissions;

public sealed record ReleaseRoundResponse(
    Guid Id,
    Guid ProductSpaceId,
    int Sequence,
    string RequiredLetter,
    string? Prompt,
    string Status,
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
    bool CanConfigure,
    bool CanOpen,
    bool CanLock,
    bool CanStartDraw,
    bool CanCancel,
    int CandidateCount,
    string? WinningName,
    string ETag);

public sealed record ReleaseRoundOverviewResponse(
    ReleaseRoundResponse? ActiveRound,
    string? SuggestedLetter,
    bool CanManage);

public sealed record RoundStateResponse(
    ReleaseRoundResponse Round,
    long StateVersion,
    int CandidateCount,
    int SubmittedCount,
    int EligibleCount,
    SubmissionResponse? OwnSubmission,
    bool CanSubmit,
    bool CanManage,
    bool CanDraw);
