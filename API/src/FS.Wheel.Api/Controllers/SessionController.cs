using FS.Wheel.Api.Authentication;
using FS.Wheel.Api.Contracts.Identity;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/me")]
[Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
public sealed class SessionController(IUserSessionService userSessionService, IAntiforgery antiforgery) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CurrentUserResponse>> GetCurrentUser(
        CancellationToken cancellationToken)
    {
        var user = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        Response.Headers["X-CSRF-TOKEN"] = antiforgery.GetAndStoreTokens(HttpContext).RequestToken;
        return Ok(new CurrentUserResponse(
            user.Id,
            user.Email,
            user.DisplayName,
            user.RoleName,
            user.MustChangePassword));
    }
}
