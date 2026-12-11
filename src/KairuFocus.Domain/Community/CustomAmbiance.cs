using System.Globalization;
using System.Text;
using KairuFocus.Domain.Common;

namespace KairuFocus.Domain.Community;

/// <summary>
/// The ambiance of a member's desk when they paste their own YouTube link: what the link points to
/// (<see cref="Kind"/>, <see cref="YouTubeId"/>) and an optional display name. The address shown is rebuilt
/// from the kind and the identifier, never stored as typed.
/// </summary>
public sealed record CustomAmbiance
{
    public const string Code = "custom";
    public const string Category = "Custom";
    public const int MaxUrlLength = 500;
    public const int MaxLabelLength = 40;
    public const int MaxYouTubeIdLength = 64;

    private const int ZeroWidthJoiner = 0x200D;

    // Characters that render empty although they are letters, symbols or marks (not Cc/Cf/Zl/Zp/Co/Cn):
    // Hangul fillers (U+115F, U+1160, U+3164, U+FFA0), braille blank (U+2800), combining grapheme joiner (U+034F),
    // object replacement character (U+FFFC), musical null notehead (U+1D159).
    private static readonly int[] BlankFillers = [0x115F, 0x1160, 0x3164, 0xFFA0, 0x2800, 0x034F, 0xFFFC, 0x1D159];

    public CustomAmbianceKind Kind { get; }
    public string YouTubeId { get; }
    public string? Label { get; }

    public string Url => Kind switch
    {
        CustomAmbianceKind.Video => $"https://www.youtube.com/watch?v={YouTubeId}",
        CustomAmbianceKind.Playlist => $"https://www.youtube.com/playlist?list={YouTubeId}",
        _ when YouTubeId.StartsWith('@') => $"https://www.youtube.com/{YouTubeId}/live",
        _ => $"https://www.youtube.com/channel/{YouTubeId}/live",
    };

    private CustomAmbiance(CustomAmbianceKind kind, string youTubeId, string? label)
    {
        Kind = kind;
        YouTubeId = youTubeId;
        Label = label;
    }

    /// <summary>Validates the address first, then the name.</summary>
    public static Result<CustomAmbiance> Create(string? url, string? label)
    {
        if (!YouTubeLink.TryParse(url, out var kind, out var youTubeId))
            return Result.Failure<CustomAmbiance>(DomainErrors.Community.InvalidYouTubeUrl);

        if (label is not null && HasHiddenCharacter(label))
            return Result.Failure<CustomAmbiance>(DomainErrors.Community.InvalidAmbianceLabel);

        var cleaned = label is null ? null : Clean(label);
        if (cleaned is not null && !HasVisibleCharacter(cleaned))
            return Result.Failure<CustomAmbiance>(DomainErrors.Community.InvalidAmbianceLabel);

        if (cleaned is { Length: > MaxLabelLength })
            return Result.Failure<CustomAmbiance>(DomainErrors.Community.AmbianceLabelTooLong);

        return Result.Success(new CustomAmbiance(kind, youTubeId, cleaned));
    }

    /// <summary>Restores an ambiance from trusted stored values (EF Core / DB) — bypasses validation.</summary>
    public static CustomAmbiance Restore(CustomAmbianceKind kind, string youTubeId, string? label) =>
        new(kind, youTubeId, label);

    // Invalid UTF-16 (lone surrogate) or a control, format (except the zero-width joiner, needed by
    // composed emoji), line/paragraph separator, private-use or unassigned character, or a blank filler.
    private static bool HasHiddenCharacter(string label)
    {
        var rest = label.AsSpan();
        while (!rest.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(rest, out var rune, out var consumed) != System.Buffers.OperationStatus.Done)
                return true;

            var hidden = Array.IndexOf(BlankFillers, rune.Value) >= 0 || Rune.GetUnicodeCategory(rune) switch
            {
                UnicodeCategory.Control => true,
                UnicodeCategory.Format => rune.Value != ZeroWidthJoiner,
                UnicodeCategory.LineSeparator => true,
                UnicodeCategory.ParagraphSeparator => true,
                UnicodeCategory.PrivateUse => true,
                UnicodeCategory.OtherNotAssigned => true,
                _ => false,
            };
            if (hidden)
                return true;

            rest = rest[consumed..];
        }

        return false;
    }

    // At least one letter, number, punctuation or symbol: joiners, variation selectors and lone combining marks show nothing.
    private static bool HasVisibleCharacter(string label)
    {
        var rest = label.AsSpan();
        while (!rest.IsEmpty)
        {
            Rune.DecodeFromUtf16(rest, out var rune, out var consumed);

            if (Rune.GetUnicodeCategory(rune) is
                UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or
                UnicodeCategory.TitlecaseLetter or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or
                UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber or
                UnicodeCategory.ConnectorPunctuation or UnicodeCategory.DashPunctuation or
                UnicodeCategory.OpenPunctuation or UnicodeCategory.ClosePunctuation or
                UnicodeCategory.InitialQuotePunctuation or UnicodeCategory.FinalQuotePunctuation or
                UnicodeCategory.OtherPunctuation or UnicodeCategory.MathSymbol or UnicodeCategory.CurrencySymbol or
                UnicodeCategory.ModifierSymbol or UnicodeCategory.OtherSymbol)
                return true;

            rest = rest[consumed..];
        }

        return false;
    }

    // Trim, NFC, runs of whitespace folded into one space; empty becomes null.
    private static string? Clean(string label)
    {
        var normalized = label.Trim().Normalize(NormalizationForm.FormC);
        var builder = new StringBuilder(normalized.Length);
        var inWhitespace = false;

        foreach (var c in normalized)
        {
            if (char.IsWhiteSpace(c))
            {
                inWhitespace = true;
                continue;
            }

            if (inWhitespace)
                builder.Append(' ');
            inWhitespace = false;
            builder.Append(c);
        }

        return builder.Length == 0 ? null : builder.ToString();
    }
}
