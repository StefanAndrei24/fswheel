using FS.Wheel.Core.Domain;

namespace FS.Wheel.Api.Authorization;

public sealed record ProductSpaceAuthorizationResource(
    Guid ProductSpaceId,
    Guid ActorUserId,
    SystemRole ActorRole);
