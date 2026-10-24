using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Rounds;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Rounds;

internal sealed class ReleaseRoundService(
    WheelDbContext dbContext,
    TimeProvider timeProvider) : IReleaseRoundService
{
    public async Task<RoundOverview?> GetOverviewAsync(
        Guid productSpaceId,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.ProductSpaces.AsNoTracking().AnyAsync(
            project => project.Id == productSpaceId,
            cancellationToken))
        {
            return null;
        }

        var rounds = await dbContext.ReleaseRounds
            .AsNoTracking()
            .Where(round => round.ProductSpaceId == productSpaceId)
            .OrderByDescending(round => round.Sequence)
            .Take(2)
            .ToListAsync(cancellationToken);
        var activeRound = rounds.FirstOrDefault(round => IsActive(round.Status));
        var lastRound = rounds.FirstOrDefault();
        var currentRound = activeRound
            ?? (lastRound?.Status == RoundStatus.Completed ? lastRound : null);
        return new RoundOverview(
            currentRound is null
                ? null
                : await ToViewAsync(currentRound, cancellationToken),
            SuggestNextLetter(lastRound?.RequiredLetter));
    }

    public async Task<ReleaseRoundView?> GetStateAsync(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var round = await dbContext.ReleaseRounds
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == roundId, cancellationToken);
        return round is null
            ? null
            : await ToViewAsync(round, cancellationToken);
    }

    public Task<Guid?> FindProductSpaceIdAsync(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        return dbContext.ReleaseRounds
            .AsNoTracking()
            .Where(round => round.Id == roundId)
            .Select(round => (Guid?)round.ProductSpaceId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ReleaseRoundCommandResult> CreateAsync(
        Guid actorUserId,
        Guid productSpaceId,
        ReleaseRoundConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var projectExists = await dbContext.ProductSpaces.AsNoTracking().AnyAsync(
            project => project.Id == productSpaceId && !project.IsArchived,
            cancellationToken);
        if (!projectExists)
        {
            return Result(ReleaseRoundCommandStatus.NotFound);
        }

        var current = await FindActiveAsync(productSpaceId, cancellationToken);
        if (current is not null)
        {
            return Result(ReleaseRoundCommandStatus.ActiveRoundExists, current);
        }

        var lastSequence = await dbContext.ReleaseRounds
            .Where(round => round.ProductSpaceId == productSpaceId)
            .Select(round => (int?)round.Sequence)
            .MaxAsync(cancellationToken) ?? 0;
        var now = timeProvider.GetUtcNow();
        var round = new ReleaseRound(
            Guid.NewGuid(),
            productSpaceId,
            lastSequence + 1,
            configuration.RequiredLetter,
            configuration.Prompt,
            configuration.SpinDurationMs,
            configuration.DeadlineAtUtc,
            now);
        dbContext.ReleaseRounds.Add(round);
        dbContext.AuditEvents.Add(CreateAudit(
            actorUserId,
            productSpaceId,
            round.Id,
            "round.created",
            now));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result(ReleaseRoundCommandStatus.Success, round);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            dbContext.ChangeTracker.Clear();
            current = await FindActiveAsync(productSpaceId, cancellationToken);
            return Result(ReleaseRoundCommandStatus.ActiveRoundExists, current);
        }
    }

    public async Task<ReleaseRoundCommandResult> UpdateAsync(
        Guid actorUserId,
        Guid roundId,
        ReleaseRoundConfiguration configuration,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var round = await dbContext.ReleaseRounds.SingleOrDefaultAsync(
            candidate => candidate.Id == roundId,
            cancellationToken);
        if (round is null)
        {
            return Result(ReleaseRoundCommandStatus.NotFound);
        }
        if (!Matches(round, expectedRowVersion))
        {
            return Result(ReleaseRoundCommandStatus.Conflict, round);
        }

        var now = timeProvider.GetUtcNow();
        try
        {
            if (!round.Configure(
                configuration.RequiredLetter,
                configuration.Prompt,
                configuration.SpinDurationMs,
                configuration.DeadlineAtUtc,
                now))
            {
                return Result(ReleaseRoundCommandStatus.Success, round);
            }
        }
        catch (RoundStateTransitionException)
        {
            return Result(ReleaseRoundCommandStatus.InvalidState, round);
        }

        dbContext.AuditEvents.Add(CreateAudit(
            actorUserId,
            round.ProductSpaceId,
            round.Id,
            "round.configured",
            now));
        return await SaveWithConcurrencyAsync(round, expectedRowVersion, cancellationToken);
    }

    public async Task<ReleaseRoundCommandResult> TransitionAsync(
        Guid actorUserId,
        Guid roundId,
        ReleaseRoundTransition transition,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken)
    {
        var round = await dbContext.ReleaseRounds.SingleOrDefaultAsync(
            candidate => candidate.Id == roundId,
            cancellationToken);
        if (round is null)
        {
            return Result(ReleaseRoundCommandStatus.NotFound);
        }
        if (!Matches(round, expectedRowVersion))
        {
            return Result(ReleaseRoundCommandStatus.Conflict, round);
        }

        var now = timeProvider.GetUtcNow();
        string action;
        try
        {
            action = transition switch
            {
                ReleaseRoundTransition.Open => Open(round, now),
                ReleaseRoundTransition.Lock => Lock(round, now),
                ReleaseRoundTransition.Cancel => Cancel(round, now),
                _ => throw new ArgumentOutOfRangeException(nameof(transition)),
            };
        }
        catch (RoundStateTransitionException)
        {
            return Result(ReleaseRoundCommandStatus.InvalidState, round);
        }

        dbContext.AuditEvents.Add(CreateAudit(
            actorUserId,
            round.ProductSpaceId,
            round.Id,
            action,
            now));
        return await SaveWithConcurrencyAsync(round, expectedRowVersion, cancellationToken);
    }

    private async Task<ReleaseRoundCommandResult> SaveWithConcurrencyAsync(
        ReleaseRound round,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken)
    {
        dbContext.Entry(round)
            .Property(candidate => candidate.RowVersion)
            .OriginalValue = expectedRowVersion;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result(ReleaseRoundCommandStatus.Success, round);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            var current = await dbContext.ReleaseRounds
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == round.Id,
                    cancellationToken);
            return Result(ReleaseRoundCommandStatus.Conflict, current);
        }
    }

    private Task<ReleaseRound?> FindActiveAsync(
        Guid productSpaceId,
        CancellationToken cancellationToken)
    {
        return dbContext.ReleaseRounds
            .AsNoTracking()
            .SingleOrDefaultAsync(
                round => round.ProductSpaceId == productSpaceId
                    && round.Status >= RoundStatus.Draft
                    && round.Status <= RoundStatus.Spinning,
                cancellationToken);
    }

    private static bool Matches(ReleaseRound round, byte[] expectedRowVersion)
    {
        return round.RowVersion.AsSpan().SequenceEqual(expectedRowVersion);
    }

    private static bool IsActive(RoundStatus status)
    {
        return status is >= RoundStatus.Draft and <= RoundStatus.Spinning;
    }

    private static char? SuggestNextLetter(char? lastLetter)
    {
        return lastLetter switch
        {
            null => 'A',
            < 'Z' => (char)(lastLetter.Value + 1),
            _ => null,
        };
    }

    private static string Open(ReleaseRound round, DateTimeOffset now)
    {
        round.Open(now);
        return "round.opened";
    }

    private static string Lock(ReleaseRound round, DateTimeOffset now)
    {
        round.Lock(now);
        return "round.locked";
    }

    private static string Cancel(ReleaseRound round, DateTimeOffset now)
    {
        round.Cancel(now);
        return "round.cancelled";
    }

    private static ReleaseRoundCommandResult Result(
        ReleaseRoundCommandStatus status,
        ReleaseRound? round = null)
    {
        return new ReleaseRoundCommandResult(
            status,
            round is null ? null : ToView(round));
    }

    private static AuditEvent CreateAudit(
        Guid actorUserId,
        Guid productSpaceId,
        Guid roundId,
        string action,
        DateTimeOffset now)
    {
        return new AuditEvent(
            Guid.NewGuid(),
            actorUserId,
            productSpaceId,
            roundId,
            action,
            metadataJson: null,
            now);
    }

    private static ReleaseRoundView ToView(ReleaseRound round)
    {
        return new ReleaseRoundView(
            round.Id,
            round.ProductSpaceId,
            round.Sequence,
            round.RequiredLetter,
            round.Prompt,
            round.Status,
            round.StateVersion,
            round.SpinDurationMs,
            round.DeadlineAtUtc,
            round.OpenedAtUtc,
            round.LockedAtUtc,
            round.StartedAtUtc,
            round.SpinEndsAtUtc,
            round.CompletedAtUtc,
            round.CancelledAtUtc,
            round.CreatedAtUtc,
            round.UpdatedAtUtc,
            0,
            null,
            round.RowVersion);
    }

    private async Task<ReleaseRoundView> ToViewAsync(
        ReleaseRound round,
        CancellationToken cancellationToken)
    {
        var candidateCount = await dbContext.EligibleSubmissions()
            .AsNoTracking()
            .CountAsync(
                submission => submission.RoundId == round.Id
                    && submission.DeletedAtUtc == null,
                cancellationToken);
        if (round.Status is RoundStatus.Spinning or RoundStatus.Completed)
        {
            candidateCount = await dbContext.DrawAudits.Where(audit => audit.RoundId == round.Id)
                .Select(audit => (int?)audit.CandidateCount).SingleOrDefaultAsync(cancellationToken) ?? candidateCount;
        }
        string? winningName = null;
        if (round.Status == RoundStatus.Completed
            && round.SelectedSubmissionId is not null)
        {
            winningName = await dbContext.Submissions
                .AsNoTracking()
                .Where(submission => submission.Id == round.SelectedSubmissionId)
                .Select(submission => submission.ProposedName)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var view = ToView(round);
        return view with
        {
            CandidateCount = candidateCount,
            WinningName = winningName,
        };
    }
}
