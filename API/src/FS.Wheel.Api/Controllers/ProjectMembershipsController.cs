using FS.Wheel.Api.Authentication;
using FS.Wheel.Api.Authorization;
using FS.Wheel.Api.Contracts.Memberships;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using FS.Wheel.Core.Memberships;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/projects/{projectId:guid}/members")]
[Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
public sealed class ProjectMembershipsController(
    IUserSessionService userSessionService,
    IProjectMembershipService membershipService,
    IAuthorizationService authorizationService) : WheelControllerBase
{
    [HttpGet]
    [ProducesResponseType<ProjectMembershipCollectionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectMembershipCollectionResponse>> List(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        if (!await CanManageAsync(projectId, actor.Id, actor.Role))
        {
            return NotFound();
        }

        var memberships = await membershipService.ListAsync(projectId, cancellationToken);
        return Ok(new ProjectMembershipCollectionResponse(
            memberships.Select(ToResponse).ToArray()));
    }

    [HttpPost]
    [ProducesResponseType<ProjectMembershipResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProjectMembershipResponse>> Add(
        Guid projectId,
        AddProjectMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var role = ProjectMembershipRole.Member;
        if (request.Role is not null && request.Role != "Member") return InvalidRole();
        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        if (!await CanManageAsync(projectId, actor.Id, actor.Role))
        {
            return NotFound();
        }

        ProjectMembershipCommandResult result;
        try
        {
            result = await membershipService.AddAsync(
                actor.Id,
                actor.TenantId,
                projectId,
                request.Email ?? string.Empty,
                role,
                cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "Invalid invitation email",
                exception.Message,
                "membership.invalid_email");
        }

        if (result.Status == ProjectMembershipCommandStatus.NotFound)
        {
            return NotFound();
        }

        if (result.Status == ProjectMembershipCommandStatus.Duplicate)
        {
            return ApiProblem(
                StatusCodes.Status409Conflict,
                "Membership already exists",
                "This user or invitation already has a current membership in the project.",
                "membership.duplicate");
        }

        var response = ToResponse(result.Membership!);
        return Created(
            $"/api/v1/projects/{projectId:D}/members/{response.Id:D}",
            response);
    }

    [HttpDelete("{membershipId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(
        Guid projectId,
        Guid membershipId,
        CancellationToken cancellationToken)
    {
        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        if (!await CanManageAsync(projectId, actor.Id, actor.Role))
        {
            return NotFound();
        }

        var result = await membershipService.RevokeAsync(
            actor.Id,
            projectId,
            membershipId,
            cancellationToken);
        return result.Status == ProjectMembershipCommandStatus.NotFound
            ? NotFound()
            : NoContent();
    }

    private async Task<bool> CanManageAsync(
        Guid projectId,
        Guid actorUserId,
        SystemRole actorRole)
    {
        var resource = new ProductSpaceAuthorizationResource(
            projectId,
            actorUserId,
            actorRole);
        var authorization = await authorizationService.AuthorizeAsync(
            User,
            resource,
            WheelAuthorizationPolicies.ProductSpaceManager);
        return authorization.Succeeded;
    }

    private ObjectResult InvalidRole()
    {
        return ApiProblem(
            StatusCodes.Status400BadRequest,
            "Invalid project role",
            "Invitations grant Member participation only; account roles are managed by the administrator.",
            "membership.invalid_role");
    }

    private static ProjectMembershipResponse ToResponse(
        ProjectMembershipView membership)
    {
        return new ProjectMembershipResponse(
            membership.Id,
            membership.ProductSpaceId,
            membership.UserId,
            membership.Email,
            membership.DisplayName,
            membership.Role.ToString(),
            membership.Status.ToString(),
            membership.CreatedAtUtc,
            membership.UpdatedAtUtc);
    }
}
