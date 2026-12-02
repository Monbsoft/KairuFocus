using KairuFocus.Domain.Common;
using KairuFocus.Domain.Identity;

namespace KairuFocus.Domain.Community;

/// <summary>
/// Opt-in presence of a user in the community. One profile per user, keyed by <see cref="UserId"/>.
/// Leaving the community deletes the profile and frees the name.
/// Invariant: a name of source <see cref="ProfileNameSource.Chosen"/> never has an avatar.
/// </summary>
public sealed class MemberProfile : AggregateRoot<UserId>
{
    // Parameter names match property names: EF Core materializes via constructor binding
    // (same pattern as XpGain).
    private MemberProfile(UserId id, ProfileName name, string nameKey, ProfileNameSource nameSource, string? avatarUrl, DateTime joinedAtUtc,
        DateTime? presenceConsentedAtUtc, string? ambianceCode,
        CustomAmbianceKind? customAmbianceKind, string? customAmbianceYouTubeId, string? customAmbianceLabel)
        : base(id)
    {
        PresenceConsentedAtUtc = presenceConsentedAtUtc;
        AmbianceCode = ambianceCode;
        CustomAmbianceKind = customAmbianceKind;
        CustomAmbianceYouTubeId = customAmbianceYouTubeId;
        CustomAmbianceLabel = customAmbianceLabel;
        Name = name;
        NameKey = nameKey;
        NameSource = nameSource;
        AvatarUrl = avatarUrl;
        JoinedAtUtc = joinedAtUtc;
    }

    public ProfileName Name { get; private set; }

    /// <summary>Copy of <see cref="ProfileName.Key"/>, stored for the unique index and the lookups by name.</summary>
    public string NameKey { get; private set; }

    public ProfileNameSource NameSource { get; private set; }
    public string? AvatarUrl { get; private set; }
    public DateTime JoinedAtUtc { get; private set; }

    /// <summary>When the member agreed to be shown as connected; null while they have not.</summary>
    public DateTime? PresenceConsentedAtUtc { get; private set; }

    public bool HasConsentedToPresence => PresenceConsentedAtUtc is not null;

    /// <summary>Code of the chosen <see cref="Ambiance"/>, null when none.</summary>
    public string? AmbianceCode { get; private set; }

    // The member's own YouTube link, stored as three columns (EF Core binds them by name). Either these or
    // AmbianceCode is set, never both: read both through Ambiance.
    public CustomAmbianceKind? CustomAmbianceKind { get; private set; }
    public string? CustomAmbianceYouTubeId { get; private set; }
    public string? CustomAmbianceLabel { get; private set; }

    /// <summary>The ambiance picked, as a catalogue code or the member's own link (never both).</summary>
    public AmbianceChoice Ambiance =>
        AmbianceChoice.FromStored(AmbianceCode, CustomAmbianceKind, CustomAmbianceYouTubeId, CustomAmbianceLabel);

    /// <summary>
    /// Creates the profile of a user joining the community. Guards throw: invalid arguments are
    /// programmer errors (name validity and uniqueness are checked upstream), not part of the normal
    /// domain flow.
    /// </summary>
    public static MemberProfile Join(UserId userId, ProfileName name, ProfileNameSource source, string? avatarUrl, DateTime joinedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(userId);
        ArgumentNullException.ThrowIfNull(name);
        if (joinedAtUtc == default)
            throw new ArgumentException("JoinedAtUtc must be a valid UTC instant.", nameof(joinedAtUtc));

        return new MemberProfile(userId, name, name.Key, source, AvatarFor(source, avatarUrl), joinedAtUtc,
            presenceConsentedAtUtc: joinedAtUtc, ambianceCode: null,
            customAmbianceKind: null, customAmbianceYouTubeId: null, customAmbianceLabel: null);
    }

    /// <summary>
    /// Replaces the name, its source and the avatar copied with it. The same name is accepted: the case
    /// or the source alone may change. Guard throws: a null name is a programmer error.
    /// </summary>
    public void ChangeName(ProfileName name, ProfileNameSource source, string? avatarUrl)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        NameKey = name.Key;
        NameSource = source;
        AvatarUrl = AvatarFor(source, avatarUrl);
    }

    /// <summary>Records the consent to presence. The first consent is kept.</summary>
    public void ConsentToPresence(DateTime nowUtc) => PresenceConsentedAtUtc ??= nowUtc;

    /// <summary>
    /// Chooses the ambiance of <paramref name="code"/>; null clears it. A code missing from
    /// <paramref name="catalogue"/> is refused and changes nothing. When it succeeds (null included) the
    /// member's own link is cleared.
    /// </summary>
    public Result ChooseAmbiance(string? code, AmbianceCatalogue catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);

        if (code is null)
        {
            AmbianceCode = null;
            ClearCustomAmbiance();
            return Result.Success();
        }

        var ambiance = catalogue.Find(code);
        if (ambiance is null)
            return Result.Failure(DomainErrors.Community.UnknownAmbiance);

        AmbianceCode = ambiance.Code;
        ClearCustomAmbiance();
        return Result.Success();
    }

    /// <summary>Chooses the member's own YouTube link; the catalogue code is cleared. Guard throws: a null link is a programmer error.</summary>
    public void ChooseCustomAmbiance(CustomAmbiance ambiance)
    {
        ArgumentNullException.ThrowIfNull(ambiance);

        AmbianceCode = null;
        CustomAmbianceKind = ambiance.Kind;
        CustomAmbianceYouTubeId = ambiance.YouTubeId;
        CustomAmbianceLabel = ambiance.Label;
    }

    private void ClearCustomAmbiance()
    {
        CustomAmbianceKind = null;
        CustomAmbianceYouTubeId = null;
        CustomAmbianceLabel = null;
    }

    // Only a GitHub name may show the avatar: the check is on GitHub, not on "not Chosen", so that
    // any other value of the enum fails on the safe side.
    private static string? AvatarFor(ProfileNameSource source, string? avatarUrl) =>
        source == ProfileNameSource.GitHub ? avatarUrl : null;
}
