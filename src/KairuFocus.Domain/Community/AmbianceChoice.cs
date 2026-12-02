namespace KairuFocus.Domain.Community;

/// <summary>
/// The ambiance a member picked: either the code of a catalogue entry or their own YouTube link, never both.
/// Both are null when none is picked.
/// </summary>
public sealed record AmbianceChoice(string? Code, CustomAmbiance? Custom)
{
    public static AmbianceChoice None { get; } = new(null, null);

    /// <summary>
    /// Rebuilds the choice from the stored columns. A link needs both its kind and its identifier; if either
    /// is missing the code applies.
    /// </summary>
    public static AmbianceChoice FromStored(string? code, CustomAmbianceKind? kind, string? youTubeId, string? label) =>
        kind is { } storedKind && youTubeId is not null
            ? new AmbianceChoice(null, CustomAmbiance.Restore(storedKind, youTubeId, label))
            : new AmbianceChoice(code, null);
}
