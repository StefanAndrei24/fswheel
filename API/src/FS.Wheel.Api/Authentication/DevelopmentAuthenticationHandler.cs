using System.Security.Claims;
using System.Text.Encodings.Web;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FS.Wheel.Api.Authentication;

internal sealed class DevelopmentAuthenticationHandler(
    IOptionsMonitor<DevelopmentAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<DevelopmentAuthenticationOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var selectedKey = Request.Headers.TryGetValue(
            WheelAuthenticationDefaults.DevelopmentUserHeader,
            out var headerValues)
            ? headerValues.ToString()
            : Options.DefaultUser;

        if (string.IsNullOrWhiteSpace(selectedKey)
            || selectedKey.Equals("anonymous", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var user = Options.Users.SingleOrDefault(candidate =>
            candidate.Key.Equals(selectedKey, StringComparison.OrdinalIgnoreCase));
        if (user is null)
        {
            return Task.FromResult(AuthenticateResult.Fail(
                "The selected development user is not configured."));
        }

        var claims = new[]
        {
            new Claim(WheelClaimTypes.TenantId, Options.TenantId.ToString("D")),
            new Claim(WheelClaimTypes.ObjectId, user.EntraObjectId.ToString("D")),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(WheelClaimTypes.SystemRole, user.Role.ToString()),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
        };
        var identity = new ClaimsIdentity(
            claims,
            Scheme.Name,
            ClaimTypes.Name,
            ClaimTypes.Role);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
