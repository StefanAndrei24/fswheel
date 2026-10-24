using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FS.Wheel.Api.Authentication;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class LoginController(IAccountService accounts, IAntiforgery antiforgery) : ControllerBase
{
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult GetCsrfToken() => Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var role = request.Role switch
        {
            "Member" => SystemRole.User,
            "Manager" => SystemRole.Manager,
            _ => throw new AccountException("account.invalid_role", "Choose Member or Manager."),
        };
        await accounts.RegisterAsync(request.DisplayName, request.Email, request.Password, role, cancellationToken);
        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await accounts.AuthenticateAsync(request.Email, request.Password, cancellationToken);
        if (user is null) return Problem(statusCode: 401, title: "Invalid email or password.");
        await HttpContext.SignInAccountAsync(user);
        return NoContent();
    }

    [HttpPost("change-password")]
    [Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var id = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await accounts.ChangePasswordAsync(id, request.CurrentPassword, request.NewPassword, cancellationToken);
        await HttpContext.SignOutAsync(WheelAuthenticationDefaults.CookieScheme);
        return NoContent();
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(WheelAuthenticationDefaults.CookieScheme);
        return NoContent();
    }
}

public sealed record LoginRequest([Required, MaxLength(320)] string Email, [Required, MaxLength(1024)] string Password);
public sealed record RegisterRequest([Required, MaxLength(200)] string DisplayName,
    [Required, MaxLength(320)] string Email, [Required, MaxLength(1024)] string Password, [Required] string Role);
public sealed record ChangePasswordRequest([Required] string CurrentPassword, [Required, MaxLength(1024)] string NewPassword);
