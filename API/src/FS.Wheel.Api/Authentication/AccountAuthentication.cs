using System.Globalization;
using System.Security.Claims;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace FS.Wheel.Api.Authentication;

internal sealed class AspNetPasswordService : IPasswordService
{
    private readonly PasswordHasher<User> hasher = new();
    public string Hash(User user, string password) => hasher.HashPassword(user, password);
    public bool Verify(User user, string password) => user.PasswordHash is not null
        && hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}

internal static class AccountAuthentication
{
    public static Task SignInAccountAsync(this HttpContext context, User user) => context.SignInAsync(
        WheelAuthenticationDefaults.CookieScheme,
        new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString("D")),
            new Claim(WheelClaimTypes.TenantId, user.TenantId.ToString("D")),
            new Claim(WheelClaimTypes.ObjectId, user.EntraObjectId.ToString("D")),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(WheelClaimTypes.SystemRole, user.Role.ToString()),
            new Claim("wheel:version", user.SecurityVersion.ToString(CultureInfo.InvariantCulture)),
        ], WheelAuthenticationDefaults.CookieScheme)));
}

internal sealed class AdministratorBootstrap(IServiceScopeFactory scopes, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAccountService>().BootstrapAsync(
            configuration["BootstrapAdmin:Email"], configuration["BootstrapAdmin:Password"], cancellationToken);
    }
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
