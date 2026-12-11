using KairuFocus.Domain.Community;

namespace KairuFocus.Application.Community.Common;

/// <param name="Category">An <see cref="AmbianceCategory"/> name.</param>
/// <param name="Url">The YouTube video of the ambiance, resolved from the catalogue (never stored).</param>
public sealed record AmbianceViewModel(string Code, string Label, string Category, string Url)
{
    public static AmbianceViewModel From(Ambiance ambiance) =>
        new(ambiance.Code, ambiance.Label, ambiance.Category.ToString(), ambiance.VideoUrl);

    /// <summary>
    /// The ambiance of <paramref name="choice"/>: the member's own link as is (an empty label when it has no
    /// name), otherwise the catalogue entry of its code; null when none, or when the code left the catalogue
    /// (it then counts as no ambiance).
    /// </summary>
    public static AmbianceViewModel? Resolve(AmbianceChoice choice, AmbianceCatalogue catalogue) =>
        choice.Custom is { } custom
            ? new AmbianceViewModel(CustomAmbiance.Code, custom.Label ?? "", CustomAmbiance.Category, custom.Url)
            : catalogue.Find(choice.Code) is { } ambiance ? From(ambiance) : null;
}
