using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Identity;

public interface IUserSessionService
{
    Task<User> GetOrCreateCurrentUserAsync(CancellationToken cancellationToken);
}
