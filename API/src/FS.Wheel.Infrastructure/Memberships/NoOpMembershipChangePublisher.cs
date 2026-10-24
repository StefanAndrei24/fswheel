using FS.Wheel.Core.Memberships;

namespace FS.Wheel.Infrastructure.Memberships;

internal sealed class NoOpMembershipChangePublisher : IMembershipChangePublisher
{
    public Task PublishAsync(
        MembershipChanged notification,
        CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
