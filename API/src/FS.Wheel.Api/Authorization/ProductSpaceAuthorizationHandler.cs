using FS.Wheel.Core.Projects;
using Microsoft.AspNetCore.Authorization;

namespace FS.Wheel.Api.Authorization;

internal sealed class ProductSpaceAuthorizationHandler(
    IProductSpaceAccessService accessService)
    : AuthorizationHandler<ProductSpaceAccessRequirement, ProductSpaceAuthorizationResource>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ProductSpaceAccessRequirement requirement,
        ProductSpaceAuthorizationResource resource)
    {
        var hasAccess = requirement.RequiresManager
            ? await accessService.CanManageAsync(
                resource.ActorUserId,
                resource.ActorRole,
                resource.ProductSpaceId,
                CancellationToken.None)
            : await accessService.CanReadAsync(
                resource.ActorUserId,
                resource.ActorRole,
                resource.ProductSpaceId,
                CancellationToken.None);
        if (hasAccess)
        {
            context.Succeed(requirement);
        }
    }
}
