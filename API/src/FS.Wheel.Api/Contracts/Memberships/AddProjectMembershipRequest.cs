namespace FS.Wheel.Api.Contracts.Memberships;

public sealed record AddProjectMembershipRequest(string? Email, string? Role = null);
