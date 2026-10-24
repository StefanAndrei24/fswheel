using System.Data;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FS.Wheel.Infrastructure.Identity;

internal sealed class AccountService(WheelDbContext db, IPasswordService passwords, TimeProvider clock, IConfiguration configuration) : IAccountService
{
    private Guid LocalTenant => Guid.Parse(configuration["Authentication:AllowedTenantId"]!);

    public async Task<User?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken)
    {
        string normalized;
        try { normalized = CompanyEmail.Normalize(email); }
        catch (ArgumentException) { return null; }
        var user = await db.Users.SingleOrDefaultAsync(user => user.NormalizedEmail == normalized
            && user.PasswordHash != null && user.IsActive, cancellationToken);
        return user is not null && passwords.Verify(user, password) ? user : null;
    }

    public Task<User?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AccountView>> ListAsync(CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(user => user.PasswordHash != null)
            .OrderBy(user => user.DisplayName)
            .Select(user => new AccountView(user.Id, user.DisplayName, user.Email,
                user.Role == SystemRole.User ? "Member" : user.Role.ToString(), user.IsActive, user.MustChangePassword))
            .ToListAsync(cancellationToken);

    public Task<User> RegisterAsync(string name, string email, string password, SystemRole role, CancellationToken cancellationToken)
    {
        if (role != SystemRole.User && role != SystemRole.Manager)
        {
            throw new AccountException("account.invalid_role", "Choose Member or Manager.");
        }
        return CreateAsync(name, email, password, role, mustChange: false, cancellationToken);
    }

    public async Task BootstrapAsync(string? email, string? password, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(user => user.Role == SystemRole.SystemAdmin && user.PasswordHash != null, cancellationToken)) return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Configure BootstrapAdmin:Email and BootstrapAdmin:Password before the first startup.");
        }
        try { await CreateAsync("Administrator", email, password, SystemRole.SystemAdmin, mustChange: true, cancellationToken); }
        catch (AccountException error) when (error.Status == 409)
        {
            db.ChangeTracker.Clear();
            if (!await db.Users.AnyAsync(user => user.Role == SystemRole.SystemAdmin && user.PasswordHash != null, cancellationToken)) throw;
        }
    }

    private async Task<User> CreateAsync(string name, string email, string password, SystemRole role, bool mustChange, CancellationToken cancellationToken)
    {
        var normalized = CompanyEmail.Normalize(email);
        ValidatePassword(password);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            throw new AccountException("account.invalid_name", "Enter your full name (up to 200 characters).");
        }
        try
        {
            return await TransactionAsync(async () =>
            {
                if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalized && user.PasswordHash != null, cancellationToken))
                {
                    throw new AccountException("account.duplicate_email", "An account with this email already exists.", 409);
                }
                var user = new User(Guid.NewGuid(), LocalTenant, Guid.NewGuid(), email.Trim(), normalized, name.Trim(), role, clock.GetUtcNow());
                user.SetPassword(passwords.Hash(user, password), mustChange, clock.GetUtcNow());
                db.Users.Add(user);
                if (role == SystemRole.Manager)
                {
                    var pending = await db.ProjectMemberships.Where(member => member.NormalizedInvitedEmail == normalized
                        && member.Status == MembershipStatus.Pending).ToListAsync(cancellationToken);
                    foreach (var membership in pending) membership.Revoke(clock.GetUtcNow());
                }
                await db.SaveChangesAsync(cancellationToken);
                return user;
            }, cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new AccountException("account.duplicate_email", "The email or administrator account already exists.", 409);
        }
    }

    public async Task ChangePasswordAsync(Guid id, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        ValidatePassword(newPassword);
        if (currentPassword == newPassword) throw new AccountException("account.same_password", "Choose a different password.");
        var user = await RequiredAsync(id, cancellationToken);
        if (!user.IsActive || !passwords.Verify(user, currentPassword))
        {
            throw new AccountException("account.wrong_password", "The current password is incorrect.");
        }
        user.SetPassword(passwords.Hash(user, newPassword), false, clock.GetUtcNow());
        await SaveAsync(cancellationToken);
    }

    public async Task ResetPasswordAsync(Guid id, string password, CancellationToken cancellationToken)
    {
        ValidatePassword(password);
        var user = await RequiredAsync(id, cancellationToken);
        user.SetPassword(passwords.Hash(user, password), true, clock.GetUtcNow());
        await SaveAsync(cancellationToken);
    }

    public async Task UpdateAccessAsync(Guid id, SystemRole? role, bool? active, CancellationToken cancellationToken)
    {
        await TransactionAsync(async () =>
        {
            var user = await RequiredAsync(id, cancellationToken);
            var nextRole = role ?? user.Role;
            if (!Enum.IsDefined(nextRole) || (nextRole == SystemRole.SystemAdmin && user.Role != nextRole)
                || (user.Role == SystemRole.SystemAdmin && (nextRole != user.Role || active == false)))
            {
                throw new AccountException("account.administrator_protected", "The unique administrator cannot be disabled, demoted or assigned to another account.");
            }
            if (user.Role == SystemRole.Manager && nextRole == SystemRole.User
                && await db.ProductSpaces.AnyAsync(space => space.CreatorUserId == id && !space.IsArchived, cancellationToken))
            {
                throw new AccountException("account.owned_spaces", "Archive this manager's Product Spaces before changing the role to Member.", 409);
            }
            var memberships = await db.ProjectMemberships.Where(member =>
                (member.UserId == id || member.NormalizedInvitedEmail == user.NormalizedEmail)
                && (member.Status == MembershipStatus.Active || member.Status == MembershipStatus.Pending)).ToListAsync(cancellationToken);
            if (nextRole != user.Role)
            {
                foreach (var membership in memberships) membership.Revoke(clock.GetUtcNow());
            }
            user.SetAccess(nextRole, active ?? user.IsActive, clock.GetUtcNow());
            var projectIds = memberships.Select(member => member.ProductSpaceId).ToArray();
            await db.ReleaseRounds.Where(round => projectIds.Contains(round.ProductSpaceId)
                && round.Status >= RoundStatus.Draft && round.Status <= RoundStatus.Spinning)
                .ExecuteUpdateAsync(update => update.SetProperty(round => round.StateVersion, round => round.StateVersion + 1), cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }

    private async Task<User> RequiredAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Users.SingleOrDefaultAsync(user => user.Id == id && user.PasswordHash != null, cancellationToken)
        ?? throw new AccountException("account.not_found", "Account not found.", 404);

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new AccountException("account.conflict", "The account changed. Refresh and try again.", 409); }
    }

    private async Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
                var result = await action();
                await transaction.CommitAsync(cancellationToken);
                return result;
            });
        }
        catch (DbUpdateConcurrencyException) { throw new AccountException("account.conflict", "The account changed. Refresh and try again.", 409); }
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length < 8 || password.Length > 1024)
        {
            throw new AccountException("account.invalid_password", "Use a password with 8-1024 characters.");
        }
    }
}
