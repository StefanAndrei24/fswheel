namespace FS.Wheel.Api.Contracts.Submissions;

public sealed record UpsertSubmissionRequest(
    string? ProposedName,
    Guid? ExistingSubmissionId = null);
