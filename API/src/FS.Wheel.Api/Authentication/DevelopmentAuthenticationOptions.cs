using FS.Wheel.Core.Domain;
using Microsoft.AspNetCore.Authentication;

namespace FS.Wheel.Api.Authentication;

public sealed class DevelopmentAuthenticationOptions : AuthenticationSchemeOptions
{
    public bool Enabled { get; set; }

    public Guid TenantId { get; set; }

    public string DefaultUser { get; set; } = string.Empty;

    public List<DevelopmentUserOptions> Users { get; set; } = [];
}

public sealed class DevelopmentUserOptions
{
    public string Key { get; set; } = string.Empty;

    public Guid EntraObjectId { get; set; }

    public string Email { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public SystemRole Role { get; set; } = SystemRole.User;
}
