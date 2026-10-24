namespace FS.Wheel.Api.Contracts.Submissions;

public sealed record SubmissionResponse(
    Guid Id,
    Guid RoundId,
    string ProposedName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record OwnSubmissionStateResponse(
    SubmissionResponse? Submission,
    bool CanSubmit,
    string? ReadOnlyReason);
