namespace FS.Wheel.Api.Contracts.History;

public sealed record ProjectHistoryResponse(
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    IReadOnlyList<ProjectHistoryItemResponse> Items);

public sealed record ProjectHistoryItemResponse(
    Guid RoundId,
    int Sequence,
    string RequiredLetter,
    string? Prompt,
    long StateVersion,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    int CandidateCount,
    string WinningName);
