using FS.Wheel.Core.Domain;

namespace FS.Wheel.Infrastructure.Persistence;

internal static class SubmissionQueries
{
    public static IQueryable<Submission> EligibleSubmissions(this WheelDbContext db) => db.Submissions.Where(submission =>
        submission.DeletedAtUtc == null && db.Users.Any(user => user.Id == submission.UserId && user.IsActive)
        && db.ProjectMemberships.Any(member => member.UserId == submission.UserId && member.Status == MembershipStatus.Active
            && db.ReleaseRounds.Any(round => round.Id == submission.RoundId && round.ProductSpaceId == member.ProductSpaceId)));
}
