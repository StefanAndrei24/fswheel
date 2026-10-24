using FS.Wheel.Api.Authentication;
using FS.Wheel.Api.Authorization;
using FS.Wheel.Api.Contracts.History;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.History;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/projects/{projectId:guid}/history")]
[Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
public sealed class ProjectHistoryController(
    IUserSessionService userSessionService,
    IProjectHistoryService historyService,
    IAuthorizationService authorizationService) : WheelControllerBase
{
    [HttpGet]
    [ProducesResponseType<ProjectHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectHistoryResponse>> Get(
        Guid projectId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "Invalid history pagination",
                "Page must be at least 1 and pageSize must be between 1 and 100.",
                "history.invalid_pagination");
        }

        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        var resource = new ProductSpaceAuthorizationResource(
            projectId,
            actor.Id,
            actor.Role);
        var authorization = await authorizationService.AuthorizeAsync(
            User,
            resource,
            WheelAuthorizationPolicies.ProductSpaceReader);
        if (!authorization.Succeeded)
        {
            return NotFound();
        }

        var history = await historyService.GetAsync(
            projectId,
            page,
            pageSize,
            cancellationToken);
        if (history is null)
        {
            return NotFound();
        }

        return Ok(new ProjectHistoryResponse(
            history.Page,
            history.PageSize,
            history.TotalCount,
            history.TotalCount == 0
                ? 0
                : (int)Math.Ceiling(history.TotalCount / (double)history.PageSize),
            history.Items.Select(item => new ProjectHistoryItemResponse(
                item.RoundId,
                item.Sequence,
                item.RequiredLetter.ToString(),
                item.Prompt,
                item.StateVersion,
                item.StartedAtUtc,
                item.CompletedAtUtc,
                item.CandidateCount,
                item.WinningName))
                .ToArray()));
    }
}
