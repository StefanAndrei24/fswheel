using FS.Wheel.Core.Domain;
using FS.Wheel.Core.History;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.History;

internal sealed class ProjectHistoryService(WheelDbContext dbContext)
    : IProjectHistoryService
{
    public async Task<ProjectHistoryPage?> GetAsync(
        Guid productSpaceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.ProductSpaces.AsNoTracking().AnyAsync(
            project => project.Id == productSpaceId,
            cancellationToken))
        {
            return null;
        }

        var query = dbContext.ReleaseRounds
            .AsNoTracking()
            .Where(round => round.ProductSpaceId == productSpaceId
                && round.Status == RoundStatus.Completed);
        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(round => round.Sequence)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(round => new
            {
                Round = round,
                CandidateCount = dbContext.DrawAudits
                    .Where(audit => audit.RoundId == round.Id)
                    .Select(audit => audit.CandidateCount)
                    .SingleOrDefault(),
                WinningName = dbContext.Submissions
                    .Where(submission => submission.Id == round.SelectedSubmissionId)
                    .Select(submission => submission.ProposedName)
                    .SingleOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => new ProjectHistoryItem(
            row.Round.Id,
            row.Round.Sequence,
            row.Round.RequiredLetter,
            row.Round.Prompt,
            row.Round.StateVersion,
            row.Round.StartedAtUtc,
            row.Round.CompletedAtUtc!.Value,
            row.CandidateCount,
            row.WinningName
                ?? throw new InvalidOperationException(
                    $"Completed round {row.Round.Id:D} has no winning name.")))
            .ToArray();
        return new ProjectHistoryPage(page, pageSize, totalCount, items);
    }
}
