using System.ComponentModel.DataAnnotations;
using KairuFocus.Application.Community.Commands.ChangeProfileName;
using KairuFocus.Application.Community.Commands.ChooseAmbiance;
using KairuFocus.Application.Community.Commands.ChooseCustomAmbiance;
using KairuFocus.Application.Community.Commands.ConsentToPresence;
using KairuFocus.Application.Community.Commands.JoinCommunity;
using KairuFocus.Application.Community.Commands.FollowGroupHost;
using KairuFocus.Application.Community.Commands.JoinOpenSprint;
using KairuFocus.Application.Community.Commands.LaunchGroupStep;
using KairuFocus.Application.Community.Commands.LeaveCommunity;
using KairuFocus.Application.Community.Commands.LeaveOrStopGroupSession;
using KairuFocus.Application.Community.Commands.RecordPresence;
using KairuFocus.Application.Community.Commands.SetSprintClosed;
using KairuFocus.Application.Community.Common;
using KairuFocus.Application.Community.Queries.GetAmbiances;
using KairuFocus.Application.Community.Queries.GetCommunityMembership;
using KairuFocus.Application.Community.Queries.GetCurrentSession;
using KairuFocus.Application.Community.Queries.GetMemberProfile;
using KairuFocus.Application.Community.Queries.GetOpenSpace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Monbsoft.BrilliantMediator.Abstractions;
using CommunityErrors = KairuFocus.Domain.Community.DomainErrors;
using PomodoroErrors = KairuFocus.Domain.Pomodoro.DomainErrors;

namespace KairuFocus.Api.Community;

/// <summary>
/// Profile, membership and open sprints of the community (spec §6.5). Error bodies are <c>{ error, code }</c>;
/// no response carries a user or session identifier.
/// </summary>
[ApiController]
[Route("api/community")]
[Authorize]
public sealed class CommunityController : ControllerBase
{
    // One text for every refusal of a name: it never tells why (reserved, another user's login, taken).
    private const string NameUnavailableText = "This name is not available.";
    private const string InvalidAmbianceRequestText = "Send either a catalogue code or a YouTube address, not both.";
    private const string LabelWithoutUrlText = "A label can only be sent with a YouTube address.";
    private const string UnexpectedErrorText = "An unexpected error occurred.";

    private readonly IMediator _mediator;

    public CommunityController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // ── Membership (UC-CO-01 to UC-CO-03) ──────────────────────────────────

    [HttpGet("membership")]
    public async Task<IActionResult> GetMembership(CancellationToken ct)
    {
        var result = await _mediator.SendAsync<GetCommunityMembershipQuery, MembershipViewModel>(
            new GetCommunityMembershipQuery(), ct);
        return Ok(result);
    }

    [HttpPost("membership")]
    public async Task<IActionResult> Join([FromBody] ProfileNameBody body, CancellationToken ct)
    {
        if (!ProfileNameSources.TryParse(body.Source, out var source))
            return InvalidName();

        var result = await _mediator.DispatchAsync<JoinCommunityCommand, JoinCommunityResult>(
            new JoinCommunityCommand(source, body.Name), ct);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetMembership), result.Membership)
            : ErrorResponse(result.Error!);
    }

    [HttpPut("membership/name")]
    public async Task<IActionResult> ChangeName([FromBody] ProfileNameBody body, CancellationToken ct)
    {
        if (!ProfileNameSources.TryParse(body.Source, out var source))
            return InvalidName();

        var result = await _mediator.DispatchAsync<ChangeProfileNameCommand, ChangeProfileNameResult>(
            new ChangeProfileNameCommand(source, body.Name), ct);

        return result.IsSuccess
            ? Ok(result.Membership)
            : ErrorResponse(result.Error!, notMemberStatus: StatusCodes.Status404NotFound);
    }

    [HttpDelete("membership")]
    public async Task<IActionResult> Leave(CancellationToken ct)
    {
        var result = await _mediator.DispatchAsync<LeaveCommunityCommand, LeaveCommunityResult>(
            new LeaveCommunityCommand(), ct);

        return result.IsSuccess
            ? NoContent()
            : ErrorResponse(result.Error!, notMemberStatus: StatusCodes.Status404NotFound);
    }

    // ── Profiles and open sprints (UC-CO-04 to UC-CO-08) ───────────────────

    [HttpGet("members/{name}")]
    public async Task<IActionResult> GetMember(string name, CancellationToken ct)
    {
        var result = await _mediator.SendAsync<GetMemberProfileQuery, GetMemberProfileResult>(
            new GetMemberProfileQuery(name), ct);

        // Same empty 404 for a malformed, unknown or non-activated name.
        return result is { Found: true, Profile: not null }
            ? Ok(result.Profile)
            : NotFound();
    }

    [HttpPost("open-sprints/{name}/join")]
    public async Task<IActionResult> JoinOpenSprint(string name, CancellationToken ct)
    {
        var result = await _mediator.DispatchAsync<JoinOpenSprintCommand, JoinOpenSprintResult>(
            new JoinOpenSprintCommand(name), ct);

        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, new { sharedEndAt = result.SharedEndAt })
            : ErrorResponse(result.Error!, notMemberStatus: StatusCodes.Status403Forbidden);
    }

    [HttpGet("current-session")]
    public async Task<IActionResult> GetCurrentSession(CancellationToken ct)
    {
        var result = await _mediator.SendAsync<GetCurrentSessionQuery, GetCurrentSessionResult?>(
            new GetCurrentSessionQuery(), ct);
        return result is null ? NoContent() : Ok(result);
    }

    /// <summary>UC-CO-10 — the host launches the next step: 201 with its end, or 204 when nobody is left
    /// (the group ended, the page starts a solo session).</summary>
    [HttpPost("current-session/steps")]
    public async Task<IActionResult> LaunchGroupStep([FromBody] GroupStepBody body, CancellationToken ct)
    {
        var result = await _mediator.DispatchAsync<LaunchGroupStepCommand, LaunchGroupStepResult>(
            new LaunchGroupStepCommand(body.Type!), ct);

        if (!result.IsSuccess)
            return ErrorResponse(result.Error!, notMemberStatus: StatusCodes.Status403Forbidden);

        return result.HostAlone
            ? NoContent()
            : StatusCode(StatusCodes.Status201Created, new { stepEndsAt = result.StepEndsAt });
    }

    /// <summary>UC-CO-14 — a participant follows the host. Always 200 with an <c>outcome</c> (a 204 could not
    /// carry the end reason nor the XP), except 403 for a non-member and 409 for another active session.</summary>
    [HttpPost("current-session/follow")]
    public async Task<IActionResult> FollowGroupHost(CancellationToken ct)
    {
        var result = await _mediator.DispatchAsync<FollowGroupHostCommand, FollowGroupHostResult>(
            new FollowGroupHostCommand(), ct);

        if (!result.IsSuccess)
            return ErrorResponse(result.Error!, notMemberStatus: StatusCodes.Status403Forbidden);

        return Ok(new
        {
            outcome = result.Outcome,
            stepType = result.StepType,
            stepEndsAt = result.StepEndsAt,
            waitLimitAt = result.WaitLimitAt,
            endReason = result.EndReason,
            xpAwarded = result.XpAwarded,
        });
    }

    [HttpDelete("current-session")]
    public async Task<IActionResult> LeaveOrStopCurrentSession(CancellationToken ct)
    {
        var result = await _mediator.DispatchAsync<LeaveOrStopGroupSessionCommand, LeaveOrStopGroupSessionResult>(
            new LeaveOrStopGroupSessionCommand(), ct);

        return result.IsSuccess
            ? NoContent()
            : ErrorResponse(result.Error!, notMemberStatus: StatusCodes.Status403Forbidden);
    }

    [HttpPut("current-sprint/closed")]
    public async Task<IActionResult> SetSprintClosed([FromBody] SprintClosedBody body, CancellationToken ct)
    {
        var result = await _mediator.DispatchAsync<SetSprintClosedCommand, SetSprintClosedResult>(
            new SetSprintClosedCommand(body.Closed!.Value), ct);

        return result.IsSuccess
            ? NoContent()
            : ErrorResponse(result.Error!);
    }

    // ── Open space, presence and ambiance (#50) ────────────────────────────

    /// <summary>Heartbeat: always 204, whether a presence was written or ignored (not a member, not consented).</summary>
    [HttpPost("presence")]
    public async Task<IActionResult> RecordPresence(CancellationToken ct)
    {
        await _mediator.DispatchAsync<RecordPresenceCommand, RecordPresenceResult>(new RecordPresenceCommand(), ct);
        return NoContent();
    }

    [HttpPut("presence/consent")]
    public async Task<IActionResult> ConsentToPresence(CancellationToken ct)
    {
        var result = await _mediator.DispatchAsync<ConsentToPresenceCommand, ConsentToPresenceResult>(
            new ConsentToPresenceCommand(), ct);

        return result.IsSuccess
            ? NoContent()
            : ErrorResponse(result.Error!);
    }

    [HttpPut("membership/ambiance")]
    public async Task<IActionResult> ChooseAmbiance([FromBody] AmbianceBody body, CancellationToken ct)
    {
        // A label alone would otherwise fall through to ChooseAmbianceCommand(null) and clear the ambiance.
        if (body.Url is null && body.Label is not null)
            return Body(StatusCodes.Status400BadRequest, LabelWithoutUrlText, "invalid-ambiance-request");

        if (body.Url is not null)
        {
            if (body.Code is not null)
                return Body(StatusCodes.Status400BadRequest, InvalidAmbianceRequestText, "invalid-ambiance-request");

            var customResult = await _mediator.DispatchAsync<ChooseCustomAmbianceCommand, ChooseCustomAmbianceResult>(
                new ChooseCustomAmbianceCommand(body.Url, body.Label), ct);

            return customResult.IsSuccess
                ? NoContent()
                : ErrorResponse(customResult.Error!);
        }

        var result = await _mediator.DispatchAsync<ChooseAmbianceCommand, ChooseAmbianceResult>(
            new ChooseAmbianceCommand(body.Code), ct);

        return result.IsSuccess
            ? NoContent()
            : ErrorResponse(result.Error!);
    }

    [HttpGet("ambiances")]
    public async Task<IActionResult> GetAmbiances(CancellationToken ct)
    {
        var result = await _mediator.SendAsync<GetAmbiancesQuery, IReadOnlyList<AmbianceViewModel>>(
            new GetAmbiancesQuery(), ct);
        return Ok(result);
    }

    [HttpGet("open-space")]
    public async Task<IActionResult> GetOpenSpace(CancellationToken ct)
    {
        var result = await _mediator.SendAsync<GetOpenSpaceQuery, GetOpenSpaceResult>(new GetOpenSpaceQuery(), ct);
        return Ok(result);
    }

    // ── Error mapping (spec §8) ────────────────────────────────────────────

    private IActionResult InvalidName() =>
        BadRequest(new { error = CommunityErrors.Community.InvalidName, code = "invalid-name" });

    /// <param name="notMemberStatus">
    /// Status of <c>NotMember</c>, which depends on the operation: 404 for the membership itself,
    /// 403 for joining a sprint.
    /// </param>
    private ObjectResult ErrorResponse(string error, int notMemberStatus = StatusCodes.Status404NotFound) =>
        error switch
        {
            CommunityErrors.Community.InvalidName =>
                Body(StatusCodes.Status400BadRequest, error, "invalid-name"),
            CommunityErrors.Community.ReservedName =>
                Body(StatusCodes.Status400BadRequest, NameUnavailableText, "name-unavailable"),
            CommunityErrors.Community.NameTaken =>
                Body(StatusCodes.Status409Conflict, NameUnavailableText, "name-unavailable"),
            CommunityErrors.Community.AlreadyMember =>
                Body(StatusCodes.Status409Conflict, error, "already-member"),
            CommunityErrors.Community.NotMember =>
                Body(notMemberStatus, error, "not-member"),
            PomodoroErrors.Pomodoro.SessionAlreadyActive or PomodoroErrors.Pomodoro.ConcurrentSessionStart =>
                Body(StatusCodes.Status409Conflict, error, "sprint-active"),
            CommunityErrors.Community.CannotJoinOwnSprint =>
                Body(StatusCodes.Status409Conflict, error, "own-sprint"),
            CommunityErrors.Community.SprintNotJoinable =>
                Body(StatusCodes.Status410Gone, error, "sprint-closed"),
            CommunityErrors.Community.NotSprintHost =>
                Body(StatusCodes.Status403Forbidden, error, "not-host"),
            CommunityErrors.Community.NoActiveSprint =>
                Body(StatusCodes.Status404NotFound, error, "no-active-sprint"),
            CommunityErrors.Community.GroupWaitingForHost =>
                Body(StatusCodes.Status410Gone, error, "waiting-for-host"),
            CommunityErrors.Community.GroupEnded =>
                Body(StatusCodes.Status410Gone, error, "group-ended"),
            CommunityErrors.Community.GroupClosed =>
                Body(StatusCodes.Status410Gone, error, "sprint-closed"),
            CommunityErrors.Community.GroupStepRunning =>
                Body(StatusCodes.Status409Conflict, error, "step-running"),
            CommunityErrors.Community.AlreadyInGroup =>
                Body(StatusCodes.Status409Conflict, error, "already-in-group"),
            CommunityErrors.Community.NotInGroup =>
                Body(StatusCodes.Status404NotFound, error, "not-in-group"),
            CommunityErrors.Community.InvalidGroupStep =>
                Body(StatusCodes.Status400BadRequest, error, "invalid-step"),
            CommunityErrors.Community.UnknownAmbiance =>
                Body(StatusCodes.Status400BadRequest, error, "unknown-ambiance"),
            CommunityErrors.Community.InvalidYouTubeUrl =>
                Body(StatusCodes.Status400BadRequest, error, "invalid-youtube-url"),
            CommunityErrors.Community.AmbianceLabelTooLong =>
                Body(StatusCodes.Status400BadRequest, error, "ambiance-label-too-long"),
            CommunityErrors.Community.InvalidAmbianceLabel =>
                Body(StatusCodes.Status400BadRequest, error, "invalid-ambiance-label"),
            // Not in the contract (UserNotFound, for example): nothing to tell the client.
            _ => StatusCode(StatusCodes.Status500InternalServerError, new { error = UnexpectedErrorText })
        };

    private ObjectResult Body(int status, string error, string code) =>
        StatusCode(status, new { error, code });
}

/// <summary>Both fields are nullable: a missing or unknown source is answered by <c>invalid-name</c>, not by a generic 400.</summary>
public sealed record ProfileNameBody(string? Source, string? Name);

public sealed record SprintClosedBody([Required] bool? Closed);

/// <summary>A missing type is a generic 400; an unknown one is answered by <c>invalid-step</c>.</summary>
public sealed record GroupStepBody([Required] string? Type);

/// <summary>
/// A null or missing code (and no url) clears the ambiance; an unknown code is answered by <c>unknown-ambiance</c>.
/// A url chooses a custom YouTube ambiance; sending both a code and a url is <c>invalid-ambiance-request</c>.
/// </summary>
public sealed record AmbianceBody(string? Code, string? Url = null, string? Label = null);
