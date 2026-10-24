namespace FS.Wheel.Api.Contracts.Submissions;

public sealed record ParticipationResponse(
    Guid RoundId,
    int CandidateCount,
    int SubmittedCount,
    int EligibleCount,
    IReadOnlyList<ParticipationEntryResponse> Participants);

public sealed record ParticipationEntryResponse(
    Guid UserId,
    string DisplayName,
    string Email,
    string Role,
    bool HasSubmitted);
