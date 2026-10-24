using System.Data;
using System.Security.Cryptography;
using System.Text;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Draws;
using FS.Wheel.Core.Rounds;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Draws;

internal sealed class DrawService(
    WheelDbContext dbContext,
    IRandomSelector randomSelector,
    TimeProvider timeProvider) : IDrawService
{
    private const string AlgorithmVersion = "crypto-rng-v1";

    public async Task<DrawCommandResult> StartAsync(
        Guid actorUserId,
        Guid roundId,
        string idempotencyKey,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        if (idempotencyKey.Length > 200)
        {
            throw new ArgumentOutOfRangeException(
                nameof(idempotencyKey),
                "The idempotency key cannot exceed 200 characters.");
        }

        var operation = $"draw.start:{roundId:N}";
        var requestHash = Hash(
            $"{roundId:N}:{Convert.ToHexString(expectedRowVersion)}");
        var strategy = dbContext.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await dbContext.Database
                    .BeginTransactionAsync(
                        IsolationLevel.Serializable,
                        cancellationToken);
                var existingRecord = await dbContext.IdempotencyRecords
                    .SingleOrDefaultAsync(
                        record => record.ActorUserId == actorUserId
                            && record.Operation == operation
                            && record.Key == idempotencyKey,
                        cancellationToken);
                if (existingRecord is not null)
                {
                    var replay = await ReplayAsync(
                        existingRecord,
                        requestHash,
                        roundId,
                        cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return replay;
                }

                var round = await dbContext.ReleaseRounds.SingleOrDefaultAsync(
                    candidate => candidate.Id == roundId,
                    cancellationToken);
                if (round is null)
                {
                    return Result(DrawCommandStatus.NotFound);
                }
                if (!round.RowVersion.AsSpan().SequenceEqual(expectedRowVersion))
                {
                    return Result(
                        DrawCommandStatus.Conflict,
                        await ToViewAsync(round, cancellationToken));
                }
                if (round.Status is not (RoundStatus.Open or RoundStatus.Locked))
                {
                    return Result(
                        DrawCommandStatus.InvalidState,
                        await ToViewAsync(round, cancellationToken));
                }

                var candidates = await dbContext.EligibleSubmissions()
                    .Where(submission => submission.RoundId == roundId
                        && submission.DeletedAtUtc == null)
                    .OrderBy(submission => submission.Id)
                    .ToListAsync(cancellationToken);
                if (candidates.Count < 2)
                {
                    return Result(
                        DrawCommandStatus.InsufficientCandidates,
                        await ToViewAsync(round, cancellationToken));
                }

                var now = timeProvider.GetUtcNow();
                var selectionIndex = randomSelector.SelectIndex(candidates.Count);
                var selected = candidates[selectionIndex];
                var idempotency = new IdempotencyRecord(
                    Guid.NewGuid(),
                    actorUserId,
                    operation,
                    idempotencyKey,
                    requestHash,
                    now);
                round.StartDraw(selected.Id, now);
                dbContext.Entry(round)
                    .Property(candidate => candidate.RowVersion)
                    .OriginalValue = expectedRowVersion;
                dbContext.DrawAudits.Add(new DrawAudit(
                    round.Id,
                    candidates.Count,
                    AlgorithmVersion,
                    CandidateSetHash(candidates.Select(candidate => candidate.Id)),
                    selectionIndex,
                    now));
                dbContext.AuditEvents.Add(new AuditEvent(
                    Guid.NewGuid(),
                    actorUserId,
                    round.ProductSpaceId,
                    round.Id,
                    "draw.started",
                    metadataJson: null,
                    now));
                idempotency.Complete(
                    200,
                    $"{{\"roundId\":\"{round.Id:D}\"}}",
                    now);
                dbContext.IdempotencyRecords.Add(idempotency);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                await dbContext.Entry(round).ReloadAsync(cancellationToken);
                return Result(
                    DrawCommandStatus.Success,
                    await ToViewAsync(round, cancellationToken));
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return Result(
                DrawCommandStatus.Conflict,
                await LoadViewAsync(roundId, cancellationToken));
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 } sql)
        {
            dbContext.ChangeTracker.Clear();
            if (sql.Message.Contains(
                "UX_IdempotencyRecords_Actor_Operation_Key",
                StringComparison.OrdinalIgnoreCase))
            {
                var record = await dbContext.IdempotencyRecords
                    .AsNoTracking()
                    .SingleAsync(
                        candidate => candidate.ActorUserId == actorUserId
                            && candidate.Operation == operation
                            && candidate.Key == idempotencyKey,
                        cancellationToken);
                return await ReplayAsync(
                    record,
                    requestHash,
                    roundId,
                    cancellationToken);
            }

            return Result(
                DrawCommandStatus.Conflict,
                await LoadViewAsync(roundId, cancellationToken));
        }
    }

    public async Task<bool> CompleteIfDueAsync(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var round = await dbContext.ReleaseRounds.SingleOrDefaultAsync(
            candidate => candidate.Id == roundId,
            cancellationToken);
        if (round is null || round.Status != RoundStatus.Spinning)
        {
            return false;
        }

        var now = timeProvider.GetUtcNow();
        if (!round.CompleteDraw(now))
        {
            return false;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<int> CompleteAllDueAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var roundIds = await dbContext.ReleaseRounds
            .AsNoTracking()
            .Where(round => round.Status == RoundStatus.Spinning
                && round.SpinEndsAtUtc <= now)
            .Select(round => round.Id)
            .ToListAsync(cancellationToken);
        var completed = 0;
        foreach (var roundId in roundIds)
        {
            if (await CompleteIfDueAsync(roundId, cancellationToken))
            {
                completed++;
            }
        }
        return completed;
    }

    private async Task<DrawCommandResult> ReplayAsync(
        IdempotencyRecord record,
        string requestHash,
        Guid roundId,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(
            record.RequestHash,
            requestHash,
            StringComparison.Ordinal))
        {
            return Result(DrawCommandStatus.IdempotencyMismatch);
        }
        if (record.Status != IdempotencyStatus.Completed)
        {
            return Result(DrawCommandStatus.IdempotencyInProgress);
        }

        return Result(
            DrawCommandStatus.Success,
            await LoadViewAsync(roundId, cancellationToken),
            isReplay: true);
    }

    private async Task<ReleaseRoundView?> LoadViewAsync(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var round = await dbContext.ReleaseRounds
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == roundId, cancellationToken);
        return round is null ? null : await ToViewAsync(round, cancellationToken);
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
            candidateCount,
            winningName,
            round.RowVersion);
    }

    private static string CandidateSetHash(IEnumerable<Guid> candidateIds)
    {
        return Hash(string.Join('\n', candidateIds.Select(id => id.ToString("N"))));
    }

    private static string Hash(string value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    private static DrawCommandResult Result(
        DrawCommandStatus status,
        ReleaseRoundView? round = null,
        bool isReplay = false)
    {
        return new DrawCommandResult(status, round, isReplay);
    }
}
