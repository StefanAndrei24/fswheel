using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Identity;

public sealed record CurrentUserIdentity(
    Guid TenantId,
    Guid EntraObjectId,
    string Email,
    string DisplayName,
    SystemRole Role);
