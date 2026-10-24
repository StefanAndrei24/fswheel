using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Submissions;

public interface ISubmissionService
{
    Task<OwnSubmissionSnapshot> GetOwnAsync(
        Guid actorUserId,
        Guid roundId,
        CancellationToken cancellationToken);

    Task<SubmissionCommandResult> UpsertAsync(
        Guid actorUserId,
        Guid roundId,
        string proposedName,
        Guid? existingSubmissionId,
        CancellationToken cancellationToken);

    Task<SubmissionCommandResult> DeleteAsync(
        Guid actorUserId,
        Guid roundId,
        CancellationToken cancellationToken);

    Task<ParticipationSummary?> GetParticipationAsync(
        Guid roundId,
        CancellationToken cancellationToken);
}

public sealed record SubmissionView(
    Guid Id,
    Guid RoundId,
    Guid UserId,
    string ProposedName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record OwnSubmissionSnapshot(
    SubmissionView? Submission,
    bool HasActiveMembership);

public sealed record SubmissionCommandResult(
    SubmissionCommandStatus Status,
    SubmissionView? Submission);

public enum SubmissionCommandStatus
{
    Success,
    NotFound,
    MembershipRequired,
    RoundClosed,
    DuplicateUser,
    DuplicateName,
}

public sealed record ParticipationSummary(
    Guid RoundId,
    int CandidateCount,
    int SubmittedCount,
    int EligibleCount,
    IReadOnlyList<ParticipationEntry> Participants);

public sealed record ParticipationEntry(
    Guid UserId,
    string DisplayName,
    string Email,
    ProjectMembershipRole Role,
    bool HasSubmitted);
