using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using FS.Wheel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FS.Wheel.Infrastructure.Identity;

internal sealed class UserSessionService(WheelDbContext db, ICurrentUser currentUser, TimeProvider clock) : IUserSessionService
{
    public async Task<User> GetOrCreateCurrentUserAsync(CancellationToken cancellationToken)
    {
        var identity = currentUser.Identity ?? throw new InvalidOperationException("An authenticated identity is required.");
        var user = await db.Users.SingleOrDefaultAsync(candidate => candidate.TenantId == identity.TenantId
            && candidate.EntraObjectId == identity.EntraObjectId, cancellationToken);
        // Cookie accounts already exist in SQL. Login never changes access or accepts invitations.
        if (user?.PasswordHash is not null) return user;
        // Explicit Development/Testing authentication retains its isolated test-profile adapter.
        if (user is null)
        {
            user = new User(Guid.NewGuid(), identity.TenantId, identity.EntraObjectId, identity.Email.Trim(),
                EmailNormalizer.Normalize(identity.Email), identity.DisplayName, identity.Role, clock.GetUtcNow());
            db.Users.Add(user);
        }
        else if (user.IsActive)
        {
            user.UpdateIdentityProfile(identity.Email.Trim(), EmailNormalizer.Normalize(identity.Email),
                identity.DisplayName, clock.GetUtcNow());
        }
        await db.SaveChangesAsync(cancellationToken);
        return user;
    }
}
