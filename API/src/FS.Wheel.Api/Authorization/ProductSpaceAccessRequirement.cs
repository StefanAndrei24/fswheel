using Microsoft.AspNetCore.Authorization;

namespace FS.Wheel.Api.Authorization;

public sealed class ProductSpaceAccessRequirement : IAuthorizationRequirement
{
    private ProductSpaceAccessRequirement(bool requiresManager)
    {
        RequiresManager = requiresManager;
    }

    public static ProductSpaceAccessRequirement Read { get; } = new(false);

    public static ProductSpaceAccessRequirement Manage { get; } = new(true);

    public bool RequiresManager { get; }
}
