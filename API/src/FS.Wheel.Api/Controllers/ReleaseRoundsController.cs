using FS.Wheel.Api.Authentication;
using FS.Wheel.Api.Authorization;
using FS.Wheel.Api.Contracts.Rounds;
using FS.Wheel.Api.Contracts.Submissions;
using FS.Wheel.Core.Domain;
using FS.Wheel.Core.Draws;
using FS.Wheel.Core.Identity;
using FS.Wheel.Core.Rounds;
using FS.Wheel.Core.Submissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FS.Wheel.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize(Policy = WheelAuthenticationDefaults.SameTenantPolicy)]
public sealed class ReleaseRoundsController(
    IUserSessionService userSessionService,
    IReleaseRoundService roundService,
    IDrawService drawService,
    ISubmissionService submissionService,
    IAuthorizationService authorizationService) : WheelControllerBase
{
    [HttpGet("projects/{projectId:guid}/rounds/current")]
    [ProducesResponseType<ReleaseRoundOverviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReleaseRoundOverviewResponse>> GetCurrent(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        if (!await CanAccessAsync(
            projectId,
            actor.Id,
            actor.Role,
            WheelAuthorizationPolicies.ProductSpaceReader))
        {
            return NotFound();
        }

        var overview = await roundService.GetOverviewAsync(projectId, cancellationToken);
        if (overview is null)
        {
            return NotFound();
        }
        if (overview.ActiveRound?.Status == RoundStatus.Spinning
            && await drawService.CompleteIfDueAsync(
                overview.ActiveRound.Id,
                cancellationToken))
        {
            overview = await roundService.GetOverviewAsync(projectId, cancellationToken);
            if (overview is null)
            {
                return NotFound();
            }
        }

        var canManage = await CanAccessAsync(
            projectId,
            actor.Id,
            actor.Role,
            WheelAuthorizationPolicies.ProductSpaceManager);
        var activeRound = overview.ActiveRound is null
            ? null
            : ToResponse(overview.ActiveRound, canManage);
        if (activeRound is not null)
        {
            Response.Headers.ETag = activeRound.ETag;
        }

        return Ok(new ReleaseRoundOverviewResponse(
            activeRound,
            overview.SuggestedLetter?.ToString(),
            canManage));
    }

    [HttpPost("projects/{projectId:guid}/rounds")]
    [ProducesResponseType<ReleaseRoundResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReleaseRoundResponse>> Create(
        Guid projectId,
        CreateReleaseRoundRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryCreateConfiguration(
            request.RequiredLetter,
            request.Prompt,
            request.SpinDurationMs ?? ReleaseRound.DefaultSpinDurationMs,
            request.DeadlineAtUtc,
            out var configuration,
            out var validationProblem))
        {
            return validationProblem!;
        }

        var actor = await userSessionService.GetOrCreateCurrentUserAsync(cancellationToken);
        if (!await CanAccessAsync(
            projectId,
            actor.Id,
            actor.Role,
            WheelAuthorizationPolicies.ProductSpaceManager))
        {
            return NotFound();
        }

        ReleaseRoundCommandResult result;
        try
        {
            result = await roundService.CreateAsync(
                actor.Id,
                projectId,
                configuration!,
                cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return InvalidConfiguration(exception.Message);
        }

        if (result.Status == ReleaseRoundCommandStatus.NotFound)
        {
            return NotFound();
        }
        if (result.Status == ReleaseRoundCommandStatus.ActiveRoundExists)
        {
            return RoundConflict(
                "An active round already exists",
                "Complete or cancel the current round before creating another one.",
                "round.active_exists",
                result.Round);
        }

        var response = ToResponse(result.Round!, canManage: true);
        Response.Headers.ETag = response.ETag;
        return Created($"/api/v1/rounds/{response.Id:D}/state", response);
    }

    [HttpGet("rounds/{roundId:guid}/state")]
    [ProducesResponseType<RoundStateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoundStateResponse>> GetState(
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

        await drawService.CompleteIfDueAsync(roundId, cancellationToken);

        var round = await roundService.GetStateAsync(roundId, cancellationToken);
        if (round is null)
        {
            return NotFound();
        }

        var canManage = await CanAccessAsync(
            access.ProductSpaceId,
            access.Actor.Id,
            access.Actor.Role,
            WheelAuthorizationPolicies.ProductSpaceManager);
        var response = ToResponse(round, canManage);
        var own = await submissionService.GetOwnAsync(
            access.Actor.Id,
            roundId,
            cancellationToken);
        var participation = await submissionService.GetParticipationAsync(
            roundId,
            cancellationToken);
        if (participation is null)
        {
            return NotFound();
        }
        var canSubmit = own.HasActiveMembership && round.Status == RoundStatus.Open;
        var ownSubmission = own.Submission is null
            ? null
            : new SubmissionResponse(
                own.Submission.Id,
                own.Submission.RoundId,
                own.Submission.ProposedName,
                own.Submission.CreatedAtUtc,
                own.Submission.UpdatedAtUtc);
        Response.Headers.ETag = response.ETag;
        return Ok(new RoundStateResponse(
            response,
            round.StateVersion,
            round.CandidateCount,
            participation.SubmittedCount,
            participation.EligibleCount,
            ownSubmission,
            canSubmit,
            canManage,
            response.CanStartDraw));
    }

    [HttpPatch("rounds/{roundId:guid}")]
    [ProducesResponseType<ReleaseRoundResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<ReleaseRoundResponse>> Update(
        Guid roundId,
        UpdateReleaseRoundRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(out var expectedRowVersion))
        {
            return IfMatchRequired();
        }
        if (!TryCreateConfiguration(
            request.RequiredLetter,
            request.Prompt,
            request.SpinDurationMs,
            request.DeadlineAtUtc,
            out var configuration,
            out var validationProblem))
        {
            return validationProblem!;
        }

        var access = await ResolveAccessAsync(
            roundId,
            WheelAuthorizationPolicies.ProductSpaceManager,
            cancellationToken);
        if (access is null)
        {
            return NotFound();
        }

        ReleaseRoundCommandResult result;
        try
        {
            result = await roundService.UpdateAsync(
                access.Actor.Id,
                roundId,
                configuration!,
                expectedRowVersion,
                cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return InvalidConfiguration(exception.Message);
        }

        return MapCommandResult(result);
    }

    [HttpPost("rounds/{roundId:guid}/open")]
    public Task<ActionResult<ReleaseRoundResponse>> Open(
        Guid roundId,
        CancellationToken cancellationToken) =>
        Transition(roundId, ReleaseRoundTransition.Open, cancellationToken);

    [HttpPost("rounds/{roundId:guid}/lock")]
    public Task<ActionResult<ReleaseRoundResponse>> Lock(
        Guid roundId,
        CancellationToken cancellationToken) =>
        Transition(roundId, ReleaseRoundTransition.Lock, cancellationToken);

    [HttpPost("rounds/{roundId:guid}/cancel")]
    public Task<ActionResult<ReleaseRoundResponse>> Cancel(
        Guid roundId,
        CancellationToken cancellationToken) =>
        Transition(roundId, ReleaseRoundTransition.Cancel, cancellationToken);

    [HttpPost("rounds/{roundId:guid}/draw")]
    [ProducesResponseType<ReleaseRoundResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<ReleaseRoundResponse>> StartDraw(
        Guid roundId,
        CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(out var expectedRowVersion))
        {
            return IfMatchRequired();
        }
        if (!Request.Headers.TryGetValue("Idempotency-Key", out var values)
            || values.Count != 1
            || string.IsNullOrWhiteSpace(values[0])
            || values[0]!.Length > 200)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "A valid Idempotency-Key header is required",
                "Use a non-empty key of at most 200 characters for each draw attempt.",
                "draw.idempotency_key_required");
        }

        var access = await ResolveAccessAsync(
            roundId,
            WheelAuthorizationPolicies.ProductSpaceManager,
            cancellationToken);
        if (access is null)
        {
            return NotFound();
        }

        DrawCommandResult result;
        try
        {
            result = await drawService.StartAsync(
                access.Actor.Id,
                roundId,
                values[0]!,
                expectedRowVersion,
                cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                "Invalid draw request",
                exception.Message,
                "draw.invalid_request");
        }

        if (result.Status == DrawCommandStatus.NotFound || result.Round is null)
        {
            return NotFound();
        }
        if (result.Status == DrawCommandStatus.InsufficientCandidates)
        {
            return RoundConflict(
                "At least two proposals are required",
                "Open the round until at least two active proposals are available.",
                "draw.insufficient_candidates",
                result.Round);
        }
        if (result.Status == DrawCommandStatus.InvalidState)
        {
            return RoundConflict(
                "Invalid round state",
                "A draw can start only from an Open or Locked round.",
                "round.invalid_state",
                result.Round);
        }
        if (result.Status == DrawCommandStatus.Conflict)
        {
            return RoundConflict(
                "The round changed",
                "Refresh the round before starting the draw again.",
                "round.concurrency_conflict",
                result.Round);
        }
        if (result.Status == DrawCommandStatus.IdempotencyMismatch)
        {
            return ApiProblem(
                StatusCodes.Status409Conflict,
                "Idempotency key already used",
                "Use the same key only for an identical draw request.",
                "draw.idempotency_mismatch");
        }
        if (result.Status == DrawCommandStatus.IdempotencyInProgress)
        {
            return ApiProblem(
                StatusCodes.Status409Conflict,
                "Draw request is still processing",
                "Reload the authoritative round state before retrying.",
                "draw.idempotency_in_progress");
        }

        var response = ToResponse(result.Round, canManage: true);
        Response.Headers.ETag = response.ETag;
        if (result.IsReplay)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
        }
        return Ok(response);
    }

    private async Task<ActionResult<ReleaseRoundResponse>> Transition(
        Guid roundId,
        ReleaseRoundTransition transition,
        CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(out var expectedRowVersion))
        {
            return IfMatchRequired();
        }

        var access = await ResolveAccessAsync(
            roundId,
            WheelAuthorizationPolicies.ProductSpaceManager,
            cancellationToken);
        if (access is null)
        {
            return NotFound();
        }

        var result = await roundService.TransitionAsync(
            access.Actor.Id,
            roundId,
            transition,
            expectedRowVersion,
            cancellationToken);
        return MapCommandResult(result);
    }

    private ActionResult<ReleaseRoundResponse> MapCommandResult(
        ReleaseRoundCommandResult result)
    {
        if (result.Status == ReleaseRoundCommandStatus.NotFound
            || result.Round is null)
        {
            return NotFound();
        }
        if (result.Status == ReleaseRoundCommandStatus.InvalidState)
        {
            return RoundConflict(
                "Invalid round state",
                "Refresh the round; this action is not allowed in its current state.",
                "round.invalid_state",
                result.Round);
        }
        if (result.Status == ReleaseRoundCommandStatus.Conflict)
        {
            return RoundConflict(
                "The round changed",
                "Refresh the round before applying the change again.",
                "round.concurrency_conflict",
                result.Round);
        }

        var response = ToResponse(result.Round, canManage: true);
        Response.Headers.ETag = response.ETag;
        return Ok(response);
    }

    private ObjectResult RoundConflict(
        string title,
        string detail,
        string code,
        ReleaseRoundView? current)
    {
        var conflict = ApiProblem(StatusCodes.Status409Conflict, title, detail, code);
        if (current is not null && conflict.Value is ProblemDetails problem)
        {
            problem.Extensions["currentETag"] = FormatETag(current.RowVersion);
        }

        return conflict;
    }

    private ObjectResult InvalidConfiguration(string detail)
    {
        return ApiProblem(
            StatusCodes.Status400BadRequest,
            "Invalid round configuration",
            detail,
            "round.invalid_configuration");
    }

    private ObjectResult IfMatchRequired()
    {
        return ApiProblem(
            StatusCodes.Status428PreconditionRequired,
            "A valid If-Match header is required",
            "Refresh the round and retry with its current ETag.",
            "round.if_match_required");
    }

    private bool TryCreateConfiguration(
        string? requiredLetter,
        string? prompt,
        int? spinDurationMs,
        DateTimeOffset? deadlineAtUtc,
        out ReleaseRoundConfiguration? configuration,
        out ObjectResult? problem)
    {
        configuration = null;
        problem = null;
        var normalizedLetter = requiredLetter?.Trim().ToUpperInvariant();
        if (normalizedLetter is not { Length: 1 }
            || normalizedLetter[0] is < 'A' or > 'Z')
        {
            problem = InvalidConfiguration(
                "RequiredLetter must contain one ASCII letter from A to Z.");
            return false;
        }
        if (spinDurationMs is null)
        {
            problem = InvalidConfiguration("SpinDurationMs is required.");
            return false;
        }

        configuration = new ReleaseRoundConfiguration(
            normalizedLetter[0],
            prompt,
            spinDurationMs.Value,
            deadlineAtUtc);
        return true;
    }

    private async Task<RoundAccess?> ResolveAccessAsync(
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
        return await CanAccessAsync(productSpaceId.Value, actor.Id, actor.Role, policy)
            ? new RoundAccess(productSpaceId.Value, actor)
            : null;
    }

    private async Task<bool> CanAccessAsync(
        Guid productSpaceId,
        Guid actorUserId,
        SystemRole actorRole,
        string policy)
    {
        var resource = new ProductSpaceAuthorizationResource(
            productSpaceId,
            actorUserId,
            actorRole);
        var authorization = await authorizationService.AuthorizeAsync(
            User,
            resource,
            policy);
        return authorization.Succeeded;
    }

    private static ReleaseRoundResponse ToResponse(
        ReleaseRoundView round,
        bool canManage)
    {
        return new ReleaseRoundResponse(
            round.Id,
            round.ProductSpaceId,
            round.Sequence,
            round.RequiredLetter.ToString(),
            round.Prompt,
            round.Status.ToString(),
            round.StateVersion,
            round.SpinDurationMs,
            round.DeadlineAtUtc,
            round.OpenedAtUtc,
            round.LockedAtUtc,
            round.StartedAtUtc,
            round.SpinEndsAtUtc,
            round.CompletedAtUtc,
            round.CancelledAtUtc,
            round.CreatedAtUtc,
            round.UpdatedAtUtc,
            canManage && round.Status == RoundStatus.Draft,
            canManage && round.Status == RoundStatus.Draft,
            canManage && round.Status == RoundStatus.Open,
            canManage
                && round.CandidateCount >= 2
                && round.Status is RoundStatus.Open or RoundStatus.Locked,
            canManage && round.Status is RoundStatus.Draft
                or RoundStatus.Open
                or RoundStatus.Locked,
            round.CandidateCount,
            round.Status == RoundStatus.Completed ? round.WinningName : null,
            FormatETag(round.RowVersion));
    }

    private sealed record RoundAccess(Guid ProductSpaceId, User Actor);
}
