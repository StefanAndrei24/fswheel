using System.Security.Claims;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;

namespace FS.Wheel.Api.Authentication;

internal sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor)
    : ICurrentUser
{
    public CurrentUserIdentity? Identity
    {
        get
        {
            var principal = httpContextAccessor.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated != true
                || !Guid.TryParse(
                    principal.FindFirstValue(WheelClaimTypes.TenantId),
                    out var tenantId)
                || !Guid.TryParse(
                    principal.FindFirstValue(WheelClaimTypes.ObjectId),
                    out var objectId)
                || string.IsNullOrWhiteSpace(
                    principal.FindFirstValue(ClaimTypes.Email))
                || string.IsNullOrWhiteSpace(principal.FindFirstValue(ClaimTypes.Name)))
            {
                return null;
            }

            var roleClaim = principal.FindFirstValue(WheelClaimTypes.SystemRole);
            var role = Enum.TryParse<SystemRole>(roleClaim, ignoreCase: true, out var parsedRole)
                ? parsedRole
                : SystemRole.User;

            return new CurrentUserIdentity(
                tenantId,
                objectId,
                principal.FindFirstValue(ClaimTypes.Email)!,
                principal.FindFirstValue(ClaimTypes.Name)!,
                role);
        }
    }
}
