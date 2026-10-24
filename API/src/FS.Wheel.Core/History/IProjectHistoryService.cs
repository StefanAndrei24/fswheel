namespace FS.Wheel.Core.History;

public interface IProjectHistoryService
{
    Task<ProjectHistoryPage?> GetAsync(
        Guid productSpaceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}

public sealed record ProjectHistoryPage(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<ProjectHistoryItem> Items);

public sealed record ProjectHistoryItem(
    Guid RoundId,
    int Sequence,
    char RequiredLetter,
    string? Prompt,
    long StateVersion,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    int CandidateCount,
    string WinningName);
