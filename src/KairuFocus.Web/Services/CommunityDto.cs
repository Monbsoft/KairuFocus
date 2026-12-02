namespace KairuFocus.Web.Services;

// ── Community profile (iteration #44) ───────────────────────────────────────
// Mirrors of the API contracts (api/community/*). The Web project does not reference the Application
// project. Calendar dates are UTC DateOnly values to display as-is; instants are DateTimeOffset values.
// No contract carries a user or session identifier.

/// <summary>GET membership. Name, NameSource ("GitHub" or "Chosen") and AvatarUrl are null for a non-member.
/// GitHubLogin is the login proposed as a name; GitHubLoginAvailable tells whether it can be taken.
/// CustomAmbianceUrl (the address as the server rewrote it) and CustomAmbianceLabel (the display name) are null
/// when the member has no YouTube link of their own; a member never has both a catalogue code and a link.</summary>
public sealed record CommunityMembershipDto(
    bool IsMember,
    string? Name,
    string? NameSource,
    string? AvatarUrl,
    string? GitHubLogin,
    bool GitHubLoginAvailable,
    bool PresenceConsented = false,
    string? AmbianceCode = null,
    string? CustomAmbianceUrl = null,
    string? CustomAmbianceLabel = null);

/// <summary>A member shown in a stack or a list: name and optional avatar.</summary>
public sealed record SprintMemberDto(string Name, string? AvatarUrl);

/// <summary>GET members/{name}. A zone is null with its *Failed flag set when its read failed;
/// OpenSprint is also null, without failure, when the member has no open sprint.</summary>
public sealed record MemberProfileDto(
    string Name,
    bool IsGitHub,
    string? AvatarUrl,
    DateOnly JoinedMonth,
    bool IsMe,
    bool ViewerIsMember,
    MemberStandingDto? Standing,
    bool StandingFailed,
    MemberActivityDto? Activity,
    bool ActivityFailed,
    OpenSprintStatusDto? OpenSprint,
    bool OpenSprintFailed);

/// <summary>All-time XP and general rank (null rank: not ranked).</summary>
public sealed record MemberStandingDto(int Xp, int? Rank);

/// <summary>Days with at least one sprint over the last 371 UTC days, ascending.</summary>
public sealed record MemberActivityDto(int Sprints, int FocusMinutes, int SprintsTogether, IReadOnlyList<ActivityDayDto> Days);

public sealed record ActivityDayDto(DateOnly Date, int Sprints);

/// <summary>Others: the group without the member and without the viewer. IncludesViewer: the viewer is already in it.</summary>
public sealed record OpenSprintStatusDto(DateTimeOffset EndsAt, IReadOnlyList<SprintMemberDto> Others, bool IncludesViewer,
    string StepType, string Phase);

/// <summary>"Actifs aujourd'hui" (part of GET open-space): members who finished a sprint today (UTC); Members lists at
/// most 5, Total counts all of them.</summary>
public sealed record ActiveTodayDto(int Total, IReadOnlyList<ActiveMemberDto> Members);

public sealed record ActiveMemberDto(string Name, string? AvatarUrl, bool IsMe);

/// <summary>GET open-space (iteration #50). Access is "Open", "NotMember" or "ConsentRequired"; the other fields are
/// empty and ActiveToday is null unless it is "Open".</summary>
public sealed record OpenSpaceDto(string Access, bool ViewerInGroup, IReadOnlyList<DeskDto> Desks,
    IReadOnlyList<ActiveMemberDto> Connected, int ConnectedTotal, ActiveTodayDto? ActiveToday);

/// <summary>One open desk: who sits there, the running step, and the host's ambiance (null when none).</summary>
public sealed record DeskDto(IReadOnlyList<ActiveMemberDto> Seated, DateTimeOffset EndsAt, string StepType,
    string Phase, bool IsClosedToJoin, AmbianceDto? Ambiance);

/// <summary>A listening ambiance of the catalogue; Category is "Lofi", "JazzBlues", "Classical" or "RelaxFocus".</summary>
public sealed record AmbianceDto(string Code, string Label, string Category, string Url);

/// <summary>GET current-session: my group session (as host or participant). Role and Phase are
/// the server strings (contract of the group-session API); WaitLimitAt and EndReason are null when they do not apply.</summary>
public sealed record CurrentGroupSessionDto(
    bool IsGroup,
    string Role,
    string Phase,
    int StepNumber,
    int SprintNumber,
    string StepType,
    DateTimeOffset StepEndsAt,
    DateTimeOffset? WaitLimitAt,
    string? EndReason,
    IReadOnlyList<SprintMemberDto> Others,
    bool IsClosedToJoin,
    AmbianceDto? Ambiance = null);

/// <summary>Session is null with Succeeded when there is none (204); Succeeded is false when the read failed.</summary>
public sealed record CurrentGroupSessionLookup(CurrentGroupSessionDto? Session, bool Succeeded);

// ── Results ─────────────────────────────────────────────────────────────────

public enum CommunityOutcome
{
    Succeeded,
    /// <summary>404: not a member (leaving then has nothing left to do).</summary>
    NotMember,
    /// <summary>Any other failure (server error, network, unreadable body).</summary>
    Failed
}

public enum MemberLookupStatus { Found, NotFound, Failed }

public sealed record MemberProfileLookup(MemberLookupStatus Status, MemberProfileDto? Profile = null);

public enum NameChangeOutcome
{
    Succeeded,
    /// <summary>400 invalid-name: the name breaks the rules.</summary>
    InvalidName,
    /// <summary>400/409 name-unavailable: reserved, taken or another user's login (the reason is never told).</summary>
    NameUnavailable,
    /// <summary>409 already-member (join only): the real state must be read again.</summary>
    AlreadyMember,
    /// <summary>404 not-member (change only).</summary>
    NotMember,
    Failed
}

/// <summary>Membership is the new state after a success.</summary>
public sealed record NameChangeResult(NameChangeOutcome Outcome, CommunityMembershipDto? Membership = null);

/// <summary>PUT membership/ambiance with a YouTube link: 204 Saved, or the reason of a 400 (read from its <c>code</c>).</summary>
public enum CustomAmbianceOutcome
{
    Saved,
    /// <summary>400 invalid-youtube-url: the address is not one of the accepted YouTube forms.</summary>
    InvalidUrl,
    /// <summary>400 ambiance-label-too-long: the display name is longer than 40 characters.</summary>
    LabelTooLong,
    /// <summary>400 invalid-ambiance-label: the display name holds an invisible or formatting character.</summary>
    InvalidLabel,
    /// <summary>Any other failure (404, server error, network, unreadable body): nothing was changed.</summary>
    Failed
}

public enum JoinSprintOutcome
{
    Succeeded,
    /// <summary>403 not-member.</summary>
    NotMember,
    /// <summary>409 sprint-active: the visitor already has a sprint.</summary>
    SprintActive,
    /// <summary>409 own-sprint.</summary>
    OwnSprint,
    /// <summary>410 sprint-closed: finished, elapsed or closed to arrivals.</summary>
    SprintClosed,
    /// <summary>410 waiting-for-host: the group is between two steps; try again shortly.</summary>
    WaitingForHost,
    Failed
}

public sealed record JoinSprintResult(JoinSprintOutcome Outcome);

/// <summary>POST current-session/steps: 201 Launched, 204 HostAlone, 409 StepRunning, 410 GroupEnded.</summary>
public enum LaunchStepOutcome { Launched, HostAlone, StepRunning, GroupEnded, Failed }

public enum FollowOutcome { NewStep, SameStep, Waiting, Ended, NotInGroup, Failed }

/// <summary>POST current-session/follow. EndReason is set when Outcome is Ended; XpAwarded is the XP credited by this call.</summary>
public sealed record FollowGroupResult(FollowOutcome Outcome, string? EndReason, int XpAwarded);

/// <summary>Body of POST follow (read by name, so a new server outcome stays Failed rather than breaking).</summary>
internal sealed record FollowBody(string? Outcome, string? EndReason, int XpAwarded);

/// <summary>Error body of the API: <c>{ error, code }</c>.</summary>
internal sealed record ApiErrorBody(string? Error, string? Code);
