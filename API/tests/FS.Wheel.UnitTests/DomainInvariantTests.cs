using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using Xunit;

namespace FS.Wheel.UnitTests;

public sealed class DomainInvariantTests
{
    private static readonly DateTimeOffset UtcNow =
        new(2026, 8, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ReleaseRoundStartsAsDraftWithTheConfiguredMvpDefaults()
    {
        var round = new ReleaseRound(
            Guid.NewGuid(),
            Guid.NewGuid(),
            sequence: 1,
            requiredLetter: 'A',
            prompt: "Name the next release",
            ReleaseRound.DefaultSpinDurationMs,
            deadlineAtUtc: null,
            UtcNow);

        Assert.Equal(RoundStatus.Draft, round.Status);
        Assert.Equal(5000, round.SpinDurationMs);
        Assert.Equal('A', round.RequiredLetter);
    }

    [Theory]
    [InlineData('a')]
    [InlineData('0')]
    [InlineData('Å')]
    public void ReleaseRoundRejectsLettersOutsideUppercaseAscii(char requiredLetter)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReleaseRound(
            Guid.NewGuid(),
            Guid.NewGuid(),
            sequence: 1,
            requiredLetter,
            prompt: null,
            ReleaseRound.DefaultSpinDurationMs,
            deadlineAtUtc: null,
            UtcNow));
    }

    [Theory]
    [InlineData(999)]
    [InlineData(15001)]
    public void ReleaseRoundRejectsSpinDurationOutsideMvpBounds(int spinDurationMs)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReleaseRound(
            Guid.NewGuid(),
            Guid.NewGuid(),
            sequence: 1,
            requiredLetter: 'A',
            prompt: null,
            spinDurationMs,
            deadlineAtUtc: null,
            UtcNow));
    }

    [Fact]
    public void PendingMembershipRequiresANormalizedInvitationEmail()
    {
        Assert.Throws<ArgumentException>(() => new ProjectMembership(
            Guid.NewGuid(),
            Guid.NewGuid(),
            userId: null,
            invitedEmail: null,
            normalizedInvitedEmail: null,
            ProjectMembershipRole.Member,
            MembershipStatus.Pending,
            UtcNow));
    }

    [Fact]
    public void ActiveMembershipRequiresAUser()
    {
        Assert.Throws<ArgumentException>(() => new ProjectMembership(
            Guid.NewGuid(),
            Guid.NewGuid(),
            userId: null,
            invitedEmail: "member@example.test",
            normalizedInvitedEmail: "MEMBER@EXAMPLE.TEST",
            ProjectMembershipRole.Member,
            MembershipStatus.Active,
            UtcNow));
    }

    [Fact]
    public void DomainTimestampsMustBeUtc()
    {
        var localTimestamp = new DateTimeOffset(
            2026,
            8,
            30,
            15,
            0,
            0,
            TimeSpan.FromHours(3));

        Assert.Throws<ArgumentException>(() => new ProductSpace(
            Guid.NewGuid(),
            "Product",
            "product",
            localTimestamp));
    }

    [Fact]
    public void DrawAuditSelectionMustBelongToTheCandidateSet()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DrawAudit(
            Guid.NewGuid(),
            candidateCount: 2,
            algorithmVersion: "rng-v1",
            candidateSetHash: "hash",
            selectionIndex: 2,
            UtcNow));
    }

    [Fact]
    public void ProductSpaceNameIsNormalizedAndSlugIsAscii()
    {
        var normalized = ProductSpaceNaming.NormalizeName("  Plăți\t Europene  ");

        Assert.Equal("Plăți Europene", normalized);
        Assert.Equal("plati-europene", ProductSpaceNaming.CreateSlugBase(normalized));
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("ab")]
    public void ProductSpaceRejectsInvalidNames(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ProductSpace(
            Guid.NewGuid(),
            name,
            "project",
            UtcNow));
    }

    [Fact]
    public void MembershipRoleCanChangeBeforeRevocation()
    {
        var membership = new ProjectMembership(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            invitedEmail: null,
            normalizedInvitedEmail: null,
            ProjectMembershipRole.Member,
            MembershipStatus.Active,
            UtcNow);

        Assert.True(membership.ChangeRole(
            ProjectMembershipRole.Manager,
            UtcNow.AddMinutes(1)));
        Assert.True(membership.Revoke(UtcNow.AddMinutes(2)));
        Assert.Equal(ProjectMembershipRole.Manager, membership.Role);
        Assert.Equal(MembershipStatus.Revoked, membership.Status);
        Assert.Throws<InvalidOperationException>(() => membership.ChangeRole(
            ProjectMembershipRole.Member,
            UtcNow.AddMinutes(3)));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("name@example.test trailing")]
    public void EmailNormalizerRejectsInvalidAddresses(string email)
    {
        Assert.Throws<ArgumentException>(() => EmailNormalizer.Normalize(email));
    }
}
