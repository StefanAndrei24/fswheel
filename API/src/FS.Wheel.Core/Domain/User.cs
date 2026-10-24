namespace FS.Wheel.Core.Domain;

public sealed class User
{
    private User()
    {
    }

    public User(
        Guid id,
        Guid tenantId,
        Guid entraObjectId,
        string email,
        string normalizedEmail,
        string displayName,
        SystemRole role,
        DateTimeOffset createdAtUtc)
    {
        Id = DomainGuard.NotEmpty(id, nameof(id));
        TenantId = DomainGuard.NotEmpty(tenantId, nameof(tenantId));
        EntraObjectId = DomainGuard.NotEmpty(entraObjectId, nameof(entraObjectId));
        Email = DomainGuard.Required(email, 320, nameof(email));
        NormalizedEmail = DomainGuard.Required(
            normalizedEmail,
            320,
            nameof(normalizedEmail));
        DisplayName = DomainGuard.Required(displayName, 200, nameof(displayName));
        Role = role;
        IsActive = true;
        CreatedAtUtc = DomainGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid EntraObjectId { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string NormalizedEmail { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public SystemRole Role { get; private set; }

    public bool IsActive { get; private set; }
    public string? PasswordHash { get; private set; }
    public bool MustChangePassword { get; private set; }
    public int SecurityVersion { get; private set; }

    public string RoleName => Role == SystemRole.User ? "Member" : Role.ToString();

    public void SetPassword(string hash, bool mustChange, DateTimeOffset now)
    {
        PasswordHash = DomainGuard.Required(hash, 512, nameof(hash));
        MustChangePassword = mustChange;
        SecurityVersion++;
        UpdatedAtUtc = DomainGuard.Utc(now, nameof(now));
    }

    public void SetAccess(SystemRole role, bool active, DateTimeOffset now)
    {
        if (Role == SystemRole.SystemAdmin && (role != Role || !active))
        {
            throw new ArgumentException("The application administrator cannot be disabled or demoted.");
        }
        Role = role;
        IsActive = active;
        SecurityVersion++;
        UpdatedAtUtc = DomainGuard.Utc(now, nameof(now));
    }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void UpdateIdentityProfile(
        string email,
        string normalizedEmail,
        string displayName,
        DateTimeOffset updatedAtUtc)
    {
        Email = DomainGuard.Required(email, 320, nameof(email));
        NormalizedEmail = DomainGuard.Required(
            normalizedEmail,
            320,
            nameof(normalizedEmail));
        DisplayName = DomainGuard.Required(displayName, 200, nameof(displayName));
        UpdatedAtUtc = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
    }
}
