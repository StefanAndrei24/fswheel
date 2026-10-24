using FS.Wheel.Api.Authentication;
using FS.Wheel.Api.Authorization;
using FS.Wheel.Api.Contracts.Projects;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using FS.Wheel.Core.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/projects")]
[Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
public sealed class ProductSpacesController(
    IUserSessionService userSessionService,
    IProductSpaceService productSpaceService,
    IAuthorizationService authorizationService) : WheelControllerBase
{
    [HttpGet]
    [ProducesResponseType<ProductSpaceCollectionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProductSpaceCollectionResponse>> List(
        CancellationToken cancellationToken)
    {
        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        var collection = await productSpaceService.ListAsync(
            actor.Id,
            actor.Role,
            cancellationToken);
        return Ok(new ProductSpaceCollectionResponse(
            collection.Items.Select(ToResponse).ToArray(),
            collection.CanCreate));
    }

    [HttpPost]
    [Authorize(Roles = "SystemAdmin,Manager")]
    [ProducesResponseType<ProductSpaceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProductSpaceResponse>> Create(
        CreateProductSpaceRequest request,
        CancellationToken cancellationToken)
    {
        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        try
        {
            var productSpace = await productSpaceService.CreateAsync(
                actor.Id,
                actor.Role,
                request.Name ?? string.Empty,
                cancellationToken);
            var response = ToResponse(productSpace);
            Response.Headers.ETag = response.ETag;
            return CreatedAtAction(nameof(Get), new { projectId = response.Id }, response);
        }
        catch (ArgumentException exception)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "Invalid product space name",
                exception.Message,
                "project.invalid_name");
        }
    }

    [HttpGet("{projectId:guid}")]
    [ProducesResponseType<ProductSpaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductSpaceResponse>> Get(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        if (!await CanAccessAsync(
            projectId,
            actor.Id,
            actor.Role,
            WheelAuthorizationPolicies.ProductSpaceReader))
        {
            return NotFound();
        }

        var productSpace = await productSpaceService.GetAsync(
            actor.Id,
            actor.Role,
            projectId,
            cancellationToken);
        if (productSpace is null)
        {
            return NotFound();
        }

        var response = ToResponse(productSpace);
        Response.Headers.ETag = response.ETag;
        return Ok(response);
    }

    [HttpPatch("{projectId:guid}")]
    [ProducesResponseType<ProductSpaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<ProductSpaceResponse>> Update(
        Guid projectId,
        UpdateProductSpaceRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Name is null && request.IsArchived is null)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "No product space changes supplied",
                "Provide a name or set isArchived to true.",
                "project.empty_update");
        }

        if (request.IsArchived == false)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "Product spaces cannot be restored",
                "The MVP supports archiving, but not restoring an archived product space.",
                "project.restore_not_supported");
        }

        if (!TryReadIfMatch(out var expectedRowVersion))
        {
            return ApiProblem(
                StatusCodes.Status428PreconditionRequired,
                "A valid If-Match header is required",
                "Refresh the product space and retry with its current ETag.",
                "project.if_match_required");
        }

        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        if (!await CanAccessAsync(
            projectId,
            actor.Id,
            actor.Role,
            WheelAuthorizationPolicies.ProductSpaceManager))
        {
            return NotFound();
        }

        ProductSpaceUpdateResult result;
        try
        {
            result = await productSpaceService.UpdateAsync(
                actor.Id,
                actor.Role,
                projectId,
                new ProductSpaceUpdate(request.Name, request.IsArchived == true),
                expectedRowVersion,
                cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "Invalid product space name",
                exception.Message,
                "project.invalid_name");
        }

        if (result.Status == ProductSpaceUpdateStatus.NotFound
            || result.ProductSpace is null)
        {
            return NotFound();
        }

        var response = ToResponse(result.ProductSpace);
        Response.Headers.ETag = response.ETag;
        if (result.Status == ProductSpaceUpdateStatus.Conflict)
        {
            var conflict = ApiProblem(
                StatusCodes.Status409Conflict,
                "The product space changed",
                "Refresh the product space before applying the change again.",
                "project.concurrency_conflict");
            if (conflict.Value is ProblemDetails details)
            {
                details.Extensions["currentETag"] = response.ETag;
            }

            return conflict;
        }

        return Ok(response);
    }

    private async Task<bool> CanAccessAsync(
        Guid productSpaceId,
        Guid actorUserId,
        SystemRole actorRole,
        string policy)
    {
        var resource = new ProductSpaceAuthorizationResource(
            productSpaceId,
            actorUserId,
            actorRole);
        var authorization = await authorizationService.AuthorizeAsync(
            User,
            resource,
            policy);
        return authorization.Succeeded;
    }

    private static ProductSpaceResponse ToResponse(ProductSpaceView productSpace)
    {
        return new ProductSpaceResponse(
            productSpace.Id,
            productSpace.Name,
            productSpace.Slug,
            productSpace.IsArchived,
            productSpace.CanManage,
            productSpace.CreatedAtUtc,
            productSpace.UpdatedAtUtc,
            FormatETag(productSpace.RowVersion),
            productSpace.ManagerName);
    }

}
