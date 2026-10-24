namespace FS.Wheel.Api.Contracts.Identity;

public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    string SystemRole,
    bool MustChangePassword = false);
