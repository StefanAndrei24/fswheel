using System.ComponentModel.DataAnnotations;
using FS.Wheel.Api.Authorization;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/admin/users")]
[Authorize(Policy = WheelAuthorizationPolicies.SystemAdministrator)]
public sealed class AccountsController(IAccountService accounts) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Ok(await accounts.ListAsync(cancellationToken));

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken)
    {
        SystemRole? role = request.Role switch
        {
            null => null,
            "Member" => SystemRole.User,
            "Manager" => SystemRole.Manager,
            _ => throw new AccountException("account.invalid_role", "Choose Member or Manager."),
        };
        await accounts.UpdateAccessAsync(id, role, request.IsActive, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> Reset(Guid id, ResetAccountPasswordRequest request, CancellationToken cancellationToken)
    {
        await accounts.ResetPasswordAsync(id, request.TemporaryPassword, cancellationToken);
        return NoContent();
    }
}

public sealed record UpdateAccountRequest(string? Role, bool? IsActive);
public sealed record ResetAccountPasswordRequest([Required, MaxLength(1024)] string TemporaryPassword);
