using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using FS.Wheel.Core.Memberships;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Memberships;

internal sealed class ProjectMembershipService(
    WheelDbContext dbContext,
    IMembershipChangePublisher publisher,
    TimeProvider timeProvider) : IProjectMembershipService
{
    public async Task<IReadOnlyList<ProjectMembershipView>> ListAsync(
        Guid productSpaceId,
        CancellationToken cancellationToken)
    {
        return await (
            from membership in dbContext.ProjectMemberships.AsNoTracking()
            join user in dbContext.Users.AsNoTracking()
                on membership.UserId equals user.Id into membershipUsers
            from user in membershipUsers.DefaultIfEmpty()
            where membership.ProductSpaceId == productSpaceId
                && membership.Status != MembershipStatus.Revoked
            orderby membership.Role descending,
                user.DisplayName,
                membership.InvitedEmail
            select new ProjectMembershipView(
                membership.Id,
                membership.ProductSpaceId,
                membership.UserId,
                user != null ? user.Email : membership.InvitedEmail!,
                user != null ? user.DisplayName : null,
                membership.Role,
                membership.Status,
                membership.CreatedAtUtc,
                membership.UpdatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<ProjectMembershipCommandResult> AddAsync(
        Guid actorUserId,
        Guid actorTenantId,
        Guid productSpaceId,
        string email,
        ProjectMembershipRole role,
        CancellationToken cancellationToken)
    {
        return await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var result = await AddCoreAsync(actorUserId, actorTenantId, productSpaceId, email, role, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    private async Task<ProjectMembershipCommandResult> AddCoreAsync(
        Guid actorUserId, Guid actorTenantId, Guid productSpaceId, string email,
        ProjectMembershipRole role, CancellationToken cancellationToken)
    {
        if (role != ProjectMembershipRole.Member) throw new ArgumentException("Invitations are for Member accounts only.");
        var normalizedEmail = CompanyEmail.Normalize(email);
        var trimmedEmail = email.Trim();
        if (!await dbContext.ProductSpaces.AnyAsync(
            productSpace => productSpace.Id == productSpaceId,
            cancellationToken))
        {
            return NotFound();
        }

        var matchingUsers = await dbContext.Users
            .Where(user => user.TenantId == actorTenantId
                && user.NormalizedEmail == normalizedEmail)
            .OrderByDescending(user => user.UpdatedAtUtc)
            .Take(2)
            .ToListAsync(cancellationToken);
        var linkedUser = matchingUsers.Count == 1 ? matchingUsers[0] : null;
        if (linkedUser is not null && linkedUser.Role != SystemRole.User)
            throw new ArgumentException("Only Member accounts can be invited to another manager's Product Space.");
        var linkedUserId = linkedUser?.Id;
        var duplicateExists = await dbContext.ProjectMemberships.AnyAsync(
            membership => membership.ProductSpaceId == productSpaceId
                && (membership.Status == MembershipStatus.Pending || membership.Status == MembershipStatus.Active)
                && (membership.NormalizedInvitedEmail == normalizedEmail
                    || (linkedUserId != null && membership.UserId == linkedUserId)
                    || (membership.UserId != null && dbContext.Users.Any(user =>
                        user.Id == membership.UserId
                        && user.NormalizedEmail == normalizedEmail))),
            cancellationToken);
        if (duplicateExists)
        {
            return Duplicate();
        }

        var now = timeProvider.GetUtcNow();
        var membership = new ProjectMembership(
            Guid.NewGuid(),
            productSpaceId,
            linkedUser?.Id,
            trimmedEmail,
            normalizedEmail,
            role,
            MembershipStatus.Pending,
            now);
        dbContext.ProjectMemberships.Add(membership);
        if (membership.Status == MembershipStatus.Active)
        {
            await AdvanceActiveRoundAsync(productSpaceId, now, cancellationToken);
        }
        dbContext.AuditEvents.Add(CreateAudit(
            actorUserId,
            productSpaceId,
            "membership.added",
            now));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Duplicate();
        }

        await PublishAsync(membership, MembershipChangeKind.Added, now, cancellationToken);
        return new ProjectMembershipCommandResult(
            ProjectMembershipCommandStatus.Success,
            ToView(membership, linkedUser));
    }

    public async Task<ProjectMembershipCommandResult> RevokeAsync(
        Guid actorUserId,
        Guid productSpaceId,
        Guid membershipId,
        CancellationToken cancellationToken)
    {
        var membership = await dbContext.ProjectMemberships.SingleOrDefaultAsync(
            candidate => candidate.Id == membershipId
                && candidate.ProductSpaceId == productSpaceId
                && candidate.Status != MembershipStatus.Revoked,
            cancellationToken);
        if (membership is null)
        {
            return NotFound();
        }

        var now = timeProvider.GetUtcNow();
        membership.Revoke(now);
        await AdvanceActiveRoundAsync(productSpaceId, now, cancellationToken);
        dbContext.AuditEvents.Add(CreateAudit(
            actorUserId,
            productSpaceId,
            "membership.revoked",
            now));
        await dbContext.SaveChangesAsync(cancellationToken);
        await PublishAsync(
            membership,
            MembershipChangeKind.Revoked,
            now,
            cancellationToken);

        return new ProjectMembershipCommandResult(
            ProjectMembershipCommandStatus.Success,
            await ToViewAsync(membership, cancellationToken));
    }

    public async Task<IReadOnlyList<InvitationView>> InvitationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking().SingleAsync(user => user.Id == userId, cancellationToken);
        if (user.Role != SystemRole.User || !user.IsActive) return [];
        return await (from invitation in dbContext.ProjectMemberships.AsNoTracking()
                      join space in dbContext.ProductSpaces on invitation.ProductSpaceId equals space.Id
                      join manager in dbContext.Users on space.CreatorUserId equals manager.Id
                      where invitation.Status == MembershipStatus.Pending && !space.IsArchived
                          && invitation.NormalizedInvitedEmail == user.NormalizedEmail
                      orderby space.Name
                      select new InvitationView(invitation.Id, space.Id, space.Name, manager.DisplayName)).ToListAsync(cancellationToken);
    }

    public async Task RespondAsync(Guid userId, Guid invitationId, bool accept, CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
                var user = await dbContext.Users.SingleAsync(user => user.Id == userId, cancellationToken);
                var invitation = await dbContext.ProjectMemberships.SingleOrDefaultAsync(member => member.Id == invitationId
                    && member.NormalizedInvitedEmail == user.NormalizedEmail, cancellationToken);
                if (invitation is null || user.Role != SystemRole.User || !user.IsActive)
                    throw new AccountException("invitation.not_found", "Invitation not found.", 404);
                if ((accept && invitation.Status == MembershipStatus.Active && invitation.UserId == userId)
                    || (!accept && invitation.Status == MembershipStatus.Declined)) return;
                if (invitation.Status != MembershipStatus.Pending || !await dbContext.ProductSpaces.AnyAsync(space =>
                    space.Id == invitation.ProductSpaceId && !space.IsArchived, cancellationToken))
                    throw new AccountException("invitation.unavailable", "This invitation is no longer available.", 409);
                if (accept) invitation.Activate(userId, timeProvider.GetUtcNow());
                else invitation.Decline(timeProvider.GetUtcNow());
                await AdvanceActiveRoundAsync(invitation.ProductSpaceId, timeProvider.GetUtcNow(), cancellationToken);
                dbContext.AuditEvents.Add(CreateAudit(userId, invitation.ProductSpaceId,
                    accept ? "membership.accepted" : "membership.declined", timeProvider.GetUtcNow()));
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AccountException("invitation.conflict", "The invitation changed. Refresh and try again.", 409);
        }
    }
    private async Task<ProjectMembershipView> ToViewAsync(
        ProjectMembership membership,
        CancellationToken cancellationToken)
    {
        var user = membership.UserId is null
            ? null
            : await dbContext.Users.AsNoTracking().SingleAsync(
                candidate => candidate.Id == membership.UserId,
                cancellationToken);
        return ToView(membership, user);
    }

    private async Task AdvanceActiveRoundAsync(
        Guid productSpaceId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await dbContext.ReleaseRounds
            .Where(
            candidate => candidate.ProductSpaceId == productSpaceId
                && candidate.Status >= RoundStatus.Draft
                && candidate.Status <= RoundStatus.Spinning)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        round => round.StateVersion,
                        round => round.StateVersion + 1)
                    .SetProperty(round => round.UpdatedAtUtc, now),
                cancellationToken);
    }

    private static ProjectMembershipView ToView(
        ProjectMembership membership,
        User? user)
    {
        return new ProjectMembershipView(
            membership.Id,
            membership.ProductSpaceId,
            membership.UserId,
            user?.Email ?? membership.InvitedEmail!,
            user?.DisplayName,
            membership.Role,
            membership.Status,
            membership.CreatedAtUtc,
            membership.UpdatedAtUtc);
    }

    private Task PublishAsync(
        ProjectMembership membership,
        MembershipChangeKind change,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return publisher.PublishAsync(
            new MembershipChanged(
                membership.ProductSpaceId,
                membership.Id,
                change,
                membership.Role,
                membership.Status,
                now),
            cancellationToken);
    }

    private static AuditEvent CreateAudit(
        Guid actorUserId,
        Guid productSpaceId,
        string action,
        DateTimeOffset now)
    {
        return new AuditEvent(
            Guid.NewGuid(),
            actorUserId,
            productSpaceId,
            roundId: null,
            action,
            metadataJson: null,
            now);
    }

    private static ProjectMembershipCommandResult NotFound()
    {
        return new ProjectMembershipCommandResult(
            ProjectMembershipCommandStatus.NotFound,
            null);
    }

    private static ProjectMembershipCommandResult Duplicate()
    {
        return new ProjectMembershipCommandResult(
            ProjectMembershipCommandStatus.Duplicate,
            null);
    }
}
