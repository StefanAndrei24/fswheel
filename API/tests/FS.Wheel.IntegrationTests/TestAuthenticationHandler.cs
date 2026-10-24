using System.Security.Claims;
using System.Text.Encodings.Web;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FS.Wheel.IntegrationTests;

internal sealed class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "WheelTest";
    public const string TenantHeader = "X-Test-Tenant-Id";
    public const string ObjectHeader = "X-Test-Object-Id";
    public const string EmailHeader = "X-Test-Email";
    public const string DisplayNameHeader = "X-Test-Display-Name";
    public const string RoleHeader = "X-Test-System-Role";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ObjectHeader, out var objectValues))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!Request.Headers.TryGetValue(TenantHeader, out var tenantValues)
            || !Guid.TryParse(tenantValues.ToString(), out var tenantId)
            || !Guid.TryParse(objectValues.ToString(), out var objectId))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid test identity."));
        }

        var email = Request.Headers.TryGetValue(EmailHeader, out var emailValues)
            ? emailValues.ToString()
            : "user@example.test";
        var displayName = Request.Headers.TryGetValue(
            DisplayNameHeader,
            out var displayNameValues)
            ? displayNameValues.ToString()
            : "Test User";
        var role = Request.Headers.TryGetValue(RoleHeader, out var roleValues)
            ? roleValues.ToString()
            : SystemRole.User.ToString();
        var claims = new[]
        {
            new Claim(WheelClaimTypes.TenantId, tenantId.ToString("D")),
            new Claim(WheelClaimTypes.ObjectId, objectId.ToString("D")),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Name, displayName),
            new Claim(WheelClaimTypes.SystemRole, role),
            new Claim(ClaimTypes.Role, role),
        };
        var identity = new ClaimsIdentity(
            claims,
            SchemeName,
            ClaimTypes.Name,
            ClaimTypes.Role);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
