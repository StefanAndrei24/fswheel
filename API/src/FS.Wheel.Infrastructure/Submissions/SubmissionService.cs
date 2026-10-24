using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Submissions;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Submissions;

internal sealed class SubmissionService(
    WheelDbContext dbContext,
    TimeProvider timeProvider) : ISubmissionService
{
    public async Task<OwnSubmissionSnapshot> GetOwnAsync(
        Guid actorUserId,
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var productSpaceId = await dbContext.ReleaseRounds
            .AsNoTracking()
            .Where(round => round.Id == roundId)
            .Select(round => (Guid?)round.ProductSpaceId)
            .SingleOrDefaultAsync(cancellationToken);
        var submission = await dbContext.Submissions
            .AsNoTracking()
            .Where(submission => submission.RoundId == roundId
                && submission.UserId == actorUserId
                && submission.DeletedAtUtc == null)
            .Select(submission => new SubmissionView(
                submission.Id,
                submission.RoundId,
                submission.UserId,
                submission.ProposedName,
                submission.CreatedAtUtc,
                submission.UpdatedAtUtc))
            .SingleOrDefaultAsync(cancellationToken);
        var hasActiveMembership = productSpaceId is not null
            && await HasActiveMembershipAsync(
                actorUserId,
                productSpaceId.Value,
                cancellationToken);
        return new OwnSubmissionSnapshot(submission, hasActiveMembership);
    }

    public async Task<SubmissionCommandResult> UpsertAsync(
        Guid actorUserId,
        Guid roundId,
        string proposedName,
        Guid? existingSubmissionId,
        CancellationToken cancellationToken)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await dbContext.Database
                    .BeginTransactionAsync(cancellationToken);
                var round = await dbContext.ReleaseRounds.SingleOrDefaultAsync(
                    candidate => candidate.Id == roundId,
                    cancellationToken);
                if (round is null)
                {
                    return Result(SubmissionCommandStatus.NotFound);
                }
                if (!await HasActiveMembershipAsync(
                    actorUserId,
                    round.ProductSpaceId,
                    cancellationToken))
                {
                    return Result(SubmissionCommandStatus.MembershipRequired);
                }
                if (round.Status != RoundStatus.Open)
                {
                    return Result(SubmissionCommandStatus.RoundClosed);
                }

                var name = SubmissionNameNormalizer.Normalize(
                    proposedName,
                    round.RequiredLetter);
                var duplicateName = await dbContext.Submissions.AnyAsync(
                    submission => submission.RoundId == roundId
                        && submission.UserId != actorUserId
                        && submission.DeletedAtUtc == null
                        && submission.NormalizedName == name.NormalizedName,
                    cancellationToken);
                if (duplicateName)
                {
                    return Result(SubmissionCommandStatus.DuplicateName);
                }

                var now = timeProvider.GetUtcNow();
                var submission = await dbContext.Submissions.SingleOrDefaultAsync(
                    candidate => candidate.RoundId == roundId
                        && candidate.UserId == actorUserId
                        && candidate.DeletedAtUtc == null,
                    cancellationToken);
                var action = "submission.updated";
                if (existingSubmissionId is null)
                {
                    if (submission is not null)
                    {
                        return Result(SubmissionCommandStatus.DuplicateUser);
                    }

                    submission = new Submission(
                        Guid.NewGuid(),
                        roundId,
                        actorUserId,
                        name.ProposedName,
                        name.NormalizedName,
                        now);
                    dbContext.Submissions.Add(submission);
                    action = "submission.created";
                }
                else if (submission is null || submission.Id != existingSubmissionId)
                {
                    return Result(SubmissionCommandStatus.DuplicateUser);
                }
                else if (!submission.ChangeName(
                    name.ProposedName,
                    name.NormalizedName,
                    now))
                {
                    await transaction.CommitAsync(cancellationToken);
                    return Result(SubmissionCommandStatus.Success, submission);
                }

                dbContext.AuditEvents.Add(CreateAudit(
                    actorUserId,
                    round.ProductSpaceId,
                    roundId,
                    action,
                    now));
                await dbContext.SaveChangesAsync(cancellationToken);
                await AdvanceRoundStateVersionAsync(round.Id, now, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Result(SubmissionCommandStatus.Success, submission);
            });
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 } sql)
        {
            dbContext.ChangeTracker.Clear();
            return sql.Message.Contains(
                "UX_Submissions_ActiveNormalizedName",
                StringComparison.OrdinalIgnoreCase)
                ? Result(SubmissionCommandStatus.DuplicateName)
                : Result(SubmissionCommandStatus.DuplicateUser);
        }
    }

    public async Task<SubmissionCommandResult> DeleteAsync(
        Guid actorUserId,
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database
                .BeginTransactionAsync(cancellationToken);
            var round = await dbContext.ReleaseRounds.SingleOrDefaultAsync(
                candidate => candidate.Id == roundId,
                cancellationToken);
            if (round is null)
            {
                return Result(SubmissionCommandStatus.NotFound);
            }
            if (!await HasActiveMembershipAsync(
                actorUserId,
                round.ProductSpaceId,
                cancellationToken))
            {
                return Result(SubmissionCommandStatus.MembershipRequired);
            }
            if (round.Status != RoundStatus.Open)
            {
                return Result(SubmissionCommandStatus.RoundClosed);
            }

            var submission = await dbContext.Submissions.SingleOrDefaultAsync(
                candidate => candidate.RoundId == roundId
                    && candidate.UserId == actorUserId
                    && candidate.DeletedAtUtc == null,
                cancellationToken);
            if (submission is null)
            {
                return Result(SubmissionCommandStatus.NotFound);
            }

            var now = timeProvider.GetUtcNow();
            submission.Delete(now);
            dbContext.AuditEvents.Add(CreateAudit(
                actorUserId,
                round.ProductSpaceId,
                roundId,
                "submission.deleted",
                now));
            await dbContext.SaveChangesAsync(cancellationToken);
            await AdvanceRoundStateVersionAsync(round.Id, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result(SubmissionCommandStatus.Success, submission);
        });
    }

    public async Task<ParticipationSummary?> GetParticipationAsync(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var round = await dbContext.ReleaseRounds
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == roundId, cancellationToken);
        if (round is null)
        {
            return null;
        }

        var participants = await (
            from membership in dbContext.ProjectMemberships.AsNoTracking()
            join user in dbContext.Users.AsNoTracking()
                on membership.UserId equals user.Id
            where membership.ProductSpaceId == round.ProductSpaceId
                && membership.Status == MembershipStatus.Active
                && user.IsActive
            orderby user.DisplayName, user.Email
            select new ParticipationEntry(
                user.Id,
                user.DisplayName,
                user.Email,
                membership.Role,
                dbContext.Submissions.Any(submission =>
                    submission.RoundId == roundId
                    && submission.UserId == user.Id
                    && submission.DeletedAtUtc == null)))
            .ToListAsync(cancellationToken);
        var submittedCount = participants.Count(participant => participant.HasSubmitted);
        return new ParticipationSummary(
            roundId,
            submittedCount,
            submittedCount,
            participants.Count,
            participants);
    }

    private Task<bool> HasActiveMembershipAsync(
        Guid actorUserId,
        Guid productSpaceId,
        CancellationToken cancellationToken)
    {
        return dbContext.ProjectMemberships.AnyAsync(
            membership => membership.ProductSpaceId == productSpaceId
                && membership.UserId == actorUserId
                && membership.Status == MembershipStatus.Active
                && dbContext.Users.Any(user => user.Id == actorUserId && user.IsActive),
            cancellationToken);
    }

    private Task<int> AdvanceRoundStateVersionAsync(
        Guid roundId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return dbContext.ReleaseRounds
            .Where(round => round.Id == roundId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        round => round.StateVersion,
                        round => round.StateVersion + 1)
                    .SetProperty(round => round.UpdatedAtUtc, now),
                cancellationToken);
    }

    private static SubmissionCommandResult Result(
        SubmissionCommandStatus status,
        Submission? submission = null)
    {
        return new SubmissionCommandResult(
            status,
            submission is null ? null : ToView(submission));
    }

    private static SubmissionView ToView(Submission submission)
    {
        return new SubmissionView(
            submission.Id,
            submission.RoundId,
            submission.UserId,
            submission.ProposedName,
            submission.CreatedAtUtc,
            submission.UpdatedAtUtc);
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
}
