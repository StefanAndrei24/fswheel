using FS.Wheel.Api.Authentication;
using FS.Wheel.Core.Identity;
using FS.Wheel.Core.Memberships;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/me/invitations")]
[Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
public sealed class InvitationsController(IProjectMembershipService invitations, IUserSessionService sessions) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var user = await sessions.GetOrCreateCurrentUserAsync(cancellationToken);
        return Ok(await invitations.InvitationsAsync(user.Id, cancellationToken));
    }

    [HttpPost("{id:guid}/accept")]
    public Task<IActionResult> Accept(Guid id, CancellationToken cancellationToken) => Respond(id, true, cancellationToken);

    [HttpPost("{id:guid}/decline")]
    public Task<IActionResult> Decline(Guid id, CancellationToken cancellationToken) => Respond(id, false, cancellationToken);

    private async Task<IActionResult> Respond(Guid id, bool accept, CancellationToken cancellationToken)
    {
        var user = await sessions.GetOrCreateCurrentUserAsync(cancellationToken);
        await invitations.RespondAsync(user.Id, id, accept, cancellationToken);
        return NoContent();
    }
}
