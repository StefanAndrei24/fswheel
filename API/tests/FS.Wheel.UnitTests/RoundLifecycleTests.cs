using FS.Wheel.Core.Domain;
using Xunit;

namespace FS.Wheel.UnitTests;

public sealed class RoundLifecycleTests
{
    private static readonly DateTimeOffset UtcNow =
        new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DraftConfigurationCanChangeBeforeOpening()
    {
        var round = CreateRound();

        var changed = round.Configure(
            'B',
            "  Updated prompt  ",
            7000,
            UtcNow.AddDays(1),
            UtcNow.AddMinutes(1));

        Assert.True(changed);
        Assert.Equal('B', round.RequiredLetter);
        Assert.Equal("Updated prompt", round.Prompt);
        Assert.Equal(7000, round.SpinDurationMs);
        Assert.Equal(UtcNow.AddDays(1), round.DeadlineAtUtc);
    }

    [Theory]
    [InlineData(RoundStatus.Draft, "open", RoundStatus.Open)]
    [InlineData(RoundStatus.Draft, "cancel", RoundStatus.Cancelled)]
    [InlineData(RoundStatus.Open, "lock", RoundStatus.Locked)]
    [InlineData(RoundStatus.Open, "cancel", RoundStatus.Cancelled)]
    [InlineData(RoundStatus.Locked, "cancel", RoundStatus.Cancelled)]
    public void ValidTransitionsReachTheExpectedState(
        RoundStatus initialStatus,
        string action,
        RoundStatus expectedStatus)
    {
        var round = CreateInState(initialStatus);

        Apply(round, action);

        Assert.Equal(expectedStatus, round.Status);
        Assert.Equal(UtcNow.AddHours(1), round.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(RoundStatus.Draft, "lock")]
    [InlineData(RoundStatus.Open, "configure")]
    [InlineData(RoundStatus.Open, "open")]
    [InlineData(RoundStatus.Locked, "configure")]
    [InlineData(RoundStatus.Locked, "open")]
    [InlineData(RoundStatus.Locked, "lock")]
    [InlineData(RoundStatus.Cancelled, "configure")]
    [InlineData(RoundStatus.Cancelled, "open")]
    [InlineData(RoundStatus.Cancelled, "lock")]
    [InlineData(RoundStatus.Cancelled, "cancel")]
    public void InvalidTransitionsAreRejected(RoundStatus initialStatus, string action)
    {
        var round = CreateInState(initialStatus);

        Assert.Throws<RoundStateTransitionException>(() => Apply(round, action));
        Assert.Equal(initialStatus, round.Status);
    }

    [Theory]
    [InlineData(RoundStatus.Open)]
    [InlineData(RoundStatus.Locked)]
    public void DrawStartsFromOpenOrLockedAndPersistsServerTimestamps(
        RoundStatus initialStatus)
    {
        var round = CreateInState(initialStatus);
        var selectedSubmissionId = Guid.NewGuid();
        var startedAt = UtcNow.AddHours(2);

        round.StartDraw(selectedSubmissionId, startedAt);

        Assert.Equal(RoundStatus.Spinning, round.Status);
        Assert.Equal(selectedSubmissionId, round.SelectedSubmissionId);
        Assert.Equal(startedAt, round.StartedAtUtc);
        Assert.Equal(
            startedAt.AddMilliseconds(ReleaseRound.DefaultSpinDurationMs),
            round.SpinEndsAtUtc);
        Assert.NotNull(round.LockedAtUtc);
    }

    [Fact]
    public void DrawCompletesOnlyAfterThePersistedEndTime()
    {
        var round = CreateInState(RoundStatus.Open);
        round.StartDraw(Guid.NewGuid(), UtcNow.AddHours(2));

        Assert.False(round.CompleteDraw(round.SpinEndsAtUtc!.Value.AddTicks(-1)));
        Assert.Equal(RoundStatus.Spinning, round.Status);
        Assert.True(round.CompleteDraw(round.SpinEndsAtUtc.Value));
        Assert.Equal(RoundStatus.Completed, round.Status);
        Assert.Equal(round.SpinEndsAtUtc, round.CompletedAtUtc);
    }

    private static ReleaseRound CreateInState(RoundStatus status)
    {
        var round = CreateRound();
        if (status is RoundStatus.Open or RoundStatus.Locked)
        {
            round.Open(UtcNow.AddMinutes(10));
        }
        if (status == RoundStatus.Locked)
        {
            round.Lock(UtcNow.AddMinutes(20));
        }
        if (status == RoundStatus.Cancelled)
        {
            round.Cancel(UtcNow.AddMinutes(10));
        }

        return round;
    }

    private static void Apply(ReleaseRound round, string action)
    {
        switch (action)
        {
            case "configure":
                round.Configure(
                    'B',
                    null,
                    ReleaseRound.DefaultSpinDurationMs,
                    null,
                    UtcNow.AddHours(1));
                break;
            case "open":
                round.Open(UtcNow.AddHours(1));
                break;
            case "lock":
                round.Lock(UtcNow.AddHours(1));
                break;
            case "cancel":
                round.Cancel(UtcNow.AddHours(1));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private static ReleaseRound CreateRound()
    {
        return new ReleaseRound(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            'A',
            "Prompt",
            ReleaseRound.DefaultSpinDurationMs,
            null,
            UtcNow);
    }
}
