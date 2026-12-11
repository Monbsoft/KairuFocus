using System.Text.RegularExpressions;

namespace KairuFocus.Domain.Community;

/// <summary>
/// Reads the address a member pasted and keeps only what the app needs: the kind of link and its identifier.
/// Only a closed list of YouTube hosts and path shapes is accepted; everything else is refused.
/// </summary>
internal static partial class YouTubeLink
{
    private static readonly HashSet<string> Hosts = new(StringComparer.Ordinal)
    {
        "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com", "youtu.be",
    };

    public static bool TryParse(string? url, out CustomAmbianceKind kind, out string youTubeId)
    {
        kind = default;
        youTubeId = string.Empty;

        var trimmed = url?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > CustomAmbiance.MaxUrlLength)
            return false;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.UserInfo.Length != 0
            || !uri.IsDefaultPort
            || !Hosts.Contains(uri.Host.ToLowerInvariant()))
            return false;

        var path = uri.AbsolutePath;
        if (path.EndsWith('/'))
            path = path[..^1];
        var segments = path.Split('/', StringSplitOptions.None)[1..];

        if (uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
            return segments.Length == 1 && TryVideo(segments[0], out kind, out youTubeId);

        switch (segments)
        {
            case ["watch"]:
                return TryVideo(QueryValue(uri.Query, "v"), out kind, out youTubeId);
            case ["live", var videoId]:
                return TryVideo(videoId, out kind, out youTubeId);
            case ["playlist"]:
                var listId = QueryValue(uri.Query, "list");
                if (listId is null || !PlaylistId().IsMatch(listId))
                    return false;
                kind = CustomAmbianceKind.Playlist;
                youTubeId = listId;
                return true;
            case [var handle, "live"] when ChannelHandle().IsMatch(handle):
                kind = CustomAmbianceKind.ChannelLive;
                youTubeId = handle;
                return true;
            case ["channel", var channelId, "live"] when ChannelId().IsMatch(channelId):
                kind = CustomAmbianceKind.ChannelLive;
                youTubeId = channelId;
                return true;
            default:
                return false;
        }
    }

    private static bool TryVideo(string? id, out CustomAmbianceKind kind, out string youTubeId)
    {
        kind = default;
        youTubeId = string.Empty;
        if (id is null || !VideoId().IsMatch(id))
            return false;

        kind = CustomAmbianceKind.Video;
        youTubeId = id;
        return true;
    }

    // First value of the key; the query is read by hand to stay independent of any framework helper.
    private static string? QueryValue(string query, string key)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            var name = separator < 0 ? pair : pair[..separator];
            if (Uri.UnescapeDataString(name) == key)
                return separator < 0 ? string.Empty : Uri.UnescapeDataString(pair[(separator + 1)..]);
        }

        return null;
    }

    // \z instead of $: $ would also accept a trailing "\n".
    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}\z", RegexOptions.CultureInvariant)]
    private static partial Regex VideoId();

    [GeneratedRegex(@"^[A-Za-z0-9_-]{2,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex PlaylistId();

    [GeneratedRegex(@"^@[A-Za-z0-9._-]{3,30}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ChannelHandle();

    [GeneratedRegex(@"^UC[A-Za-z0-9_-]{22}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ChannelId();
}
