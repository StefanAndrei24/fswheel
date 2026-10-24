using FS.Wheel.Api.Authentication;
using FS.Wheel.Api.Authorization;
using FS.Wheel.Api.Contracts.Submissions;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Identity;
using FS.Wheel.Core.Rounds;
using FS.Wheel.Core.Submissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1/rounds/{roundId:guid}")]
[Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
public sealed class SubmissionsController(
    IUserSessionService userSessionService,
    IReleaseRoundService roundService,
    ISubmissionService submissionService,
    IAuthorizationService authorizationService) : WheelControllerBase
{
    [HttpGet("submission")]
    [ProducesResponseType<OwnSubmissionStateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OwnSubmissionStateResponse>> GetOwn(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var access = await ResolveAccessAsync(
            roundId,
            WheelAuthorizationPolicies.ProductSpaceReader,
            cancellationToken);
        if (access is null)
        {
            return NotFound();
        }

        var round = await roundService.GetStateAsync(roundId, cancellationToken);
        if (round is null)
        {
            return NotFound();
        }
        var snapshot = await submissionService.GetOwnAsync(
            access.Actor.Id,
            roundId,
            cancellationToken);
        var canSubmit = snapshot.HasActiveMembership && round.Status == RoundStatus.Open;
        return Ok(new OwnSubmissionStateResponse(
            snapshot.Submission is null ? null : ToResponse(snapshot.Submission),
            canSubmit,
            canSubmit ? null : ReadOnlyReason(round.Status, snapshot.HasActiveMembership)));
    }

    [HttpPut("submission")]
    [ProducesResponseType<SubmissionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SubmissionResponse>> Upsert(
        Guid roundId,
        UpsertSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        var access = await ResolveAccessAsync(
            roundId,
            WheelAuthorizationPolicies.ProductSpaceReader,
            cancellationToken);
        if (access is null)
        {
            return NotFound();
        }

        SubmissionCommandResult result;
        try
        {
            result = await submissionService.UpsertAsync(
                access.Actor.Id,
                roundId,
                request.ProposedName ?? string.Empty,
                request.ExistingSubmissionId,
                cancellationToken);
        }
        catch (SubmissionNameValidationException exception)
        {
            return exception.Error == SubmissionNameValidationError.InvalidLetter
                ? ApiProblem(
                    StatusCodes.Status422UnprocessableEntity,
                    "Invalid required letter",
                    exception.Message,
                    "submission.invalid_letter")
                : ApiProblem(
                    StatusCodes.Status400BadRequest,
                    "Invalid release name",
                    exception.Message,
                    "submission.invalid_name");
        }

        var error = MapError(result.Status);
        if (error is not null)
        {
            return new ActionResult<SubmissionResponse>((ActionResult)error);
        }

        return Ok(ToResponse(result.Submission!));
    }

    [HttpDelete("submission")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteOwn(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var access = await ResolveAccessAsync(
            roundId,
            WheelAuthorizationPolicies.ProductSpaceReader,
            cancellationToken);
        if (access is null)
        {
            return NotFound();
        }

        var result = await submissionService.DeleteAsync(
            access.Actor.Id,
            roundId,
            cancellationToken);
        return MapError(result.Status) ?? NoContent();
    }

    [HttpGet("participation")]
    [ProducesResponseType<ParticipationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ParticipationResponse>> GetParticipation(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        var access = await ResolveAccessAsync(
            roundId,
            WheelAuthorizationPolicies.ProductSpaceManager,
            cancellationToken);
        if (access is null)
        {
            return NotFound();
        }

        var summary = await submissionService.GetParticipationAsync(
            roundId,
            cancellationToken);
        if (summary is null)
        {
            return NotFound();
        }

        return Ok(new ParticipationResponse(
            summary.RoundId,
            summary.CandidateCount,
            summary.SubmittedCount,
            summary.EligibleCount,
            summary.Participants.Select(participant => new ParticipationEntryResponse(
                participant.UserId,
                participant.DisplayName,
                participant.Email,
                participant.Role.ToString(),
                participant.HasSubmitted)).ToArray()));
    }

    private IActionResult? MapError(SubmissionCommandStatus status)
    {
        return status switch
        {
            SubmissionCommandStatus.Success => null,
            SubmissionCommandStatus.NotFound => NotFound(),
            SubmissionCommandStatus.MembershipRequired => ApiProblem(
                StatusCodes.Status403Forbidden,
                "Active membership required",
                "Only active project members can submit a release name.",
                "submission.membership_required"),
            SubmissionCommandStatus.RoundClosed => ApiProblem(
                StatusCodes.Status409Conflict,
                "The round is not open",
                "Proposals can be changed only while the round is Open.",
                "round.invalid_state"),
            SubmissionCommandStatus.DuplicateUser => ApiProblem(
                StatusCodes.Status409Conflict,
                "A proposal already exists",
                "Refresh the round before editing your current proposal.",
                "submission.duplicate_user"),
            SubmissionCommandStatus.DuplicateName => ApiProblem(
                StatusCodes.Status409Conflict,
                "Release name already proposed",
                "Choose another release name.",
                "submission.duplicate_name"),
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
    }

    private async Task<SubmissionAccess?> ResolveAccessAsync(
        Guid roundId,
        string policy,
        CancellationToken cancellationToken)
    {
        var productSpaceId = await roundService.FindProductSpaceIdAsync(
            roundId,
            cancellationToken);
        if (productSpaceId is null)
        {
            return null;
        }

        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        var resource = new ProductSpaceAuthorizationResource(
            productSpaceId.Value,
            actor.Id,
            actor.Role);
        var authorization = await authorizationService.AuthorizeAsync(
            User,
            resource,
            policy);
        return authorization.Succeeded
            ? new SubmissionAccess(actor)
            : null;
    }

    private static string ReadOnlyReason(
        RoundStatus status,
        bool hasActiveMembership)
    {
        if (!hasActiveMembership)
        {
            return "An active project membership is required to propose a name.";
        }

        return status switch
        {
            RoundStatus.Draft => "Proposals become available when the round opens.",
            RoundStatus.Locked => "The round is locked; your proposal is read-only.",
            RoundStatus.Cancelled => "The round was cancelled.",
            RoundStatus.Spinning or RoundStatus.Completed =>
                "The draw has started; your proposal is read-only.",
            _ => "Proposals are not available in the current round state.",
        };
    }

    private static SubmissionResponse ToResponse(SubmissionView submission)
    {
        return new SubmissionResponse(
            submission.Id,
            submission.RoundId,
            submission.ProposedName,
            submission.CreatedAtUtc,
            submission.UpdatedAtUtc);
    }

    private sealed record SubmissionAccess(User Actor);
}
