using KairuFocus.Domain.Community;
using CommunityErrors = KairuFocus.Domain.Community.DomainErrors;

namespace KairuFocus.Domain.Tests.Community;

public sealed class CustomAmbianceTests
{
    // Shapes of real identifiers, not verified videos.
    private const string PL = "PLabcdefghijklmnopqrstuvwxyz012345";
    private const string UC = "UCabcdefghijklmnopqrstuv";
    // Shape of an album playlist id (41 characters), not a verified id.
    private const string OLAK = "OLAK5uy_abcdefghijklmnopqrstuvwxyz0123456";
    private const string ValidUrl = "https://www.youtube.com/watch?v=rFZHOHl-L8A";

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=rFZHOHl-L8A", CustomAmbianceKind.Video, "rFZHOHl-L8A", "https://www.youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("  https://youtu.be/rFZHOHl-L8A?si=AbC123  ", CustomAmbianceKind.Video, "rFZHOHl-L8A", "https://www.youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("http://youtube.com/watch?t=30&v=rFZHOHl-L8A", CustomAmbianceKind.Video, "rFZHOHl-L8A", "https://www.youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("https://m.youtube.com/watch?v=rFZHOHl-L8A#x", CustomAmbianceKind.Video, "rFZHOHl-L8A", "https://www.youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("https://music.youtube.com/watch?v=rFZHOHl-L8A&list=" + PL, CustomAmbianceKind.Video, "rFZHOHl-L8A", "https://www.youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("https://WWW.YouTube.com/live/rFZHOHl-L8A/", CustomAmbianceKind.Video, "rFZHOHl-L8A", "https://www.youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("https://www.youtube.com/playlist?list=" + PL, CustomAmbianceKind.Playlist, PL, "https://www.youtube.com/playlist?list=" + PL)]
    [InlineData("https://www.youtube.com/playlist?list=" + OLAK, CustomAmbianceKind.Playlist, OLAK, "https://www.youtube.com/playlist?list=" + OLAK)]
    [InlineData("https://www.youtube.com/playlist?list=UUSJ4gkVC6NrvII8umztf0Ow", CustomAmbianceKind.Playlist, "UUSJ4gkVC6NrvII8umztf0Ow", "https://www.youtube.com/playlist?list=UUSJ4gkVC6NrvII8umztf0Ow")]
    [InlineData("https://www.youtube.com/@LofiGirl/live", CustomAmbianceKind.ChannelLive, "@LofiGirl", "https://www.youtube.com/@LofiGirl/live")]
    [InlineData("https://www.youtube.com/channel/" + UC + "/live", CustomAmbianceKind.ChannelLive, UC, "https://www.youtube.com/channel/" + UC + "/live")]
    public void Should_ParseLink_When_AddressIsAccepted(string url, CustomAmbianceKind kind, string id, string shown)
    {
        var result = CustomAmbiance.Create(url, null);

        Assert.True(result.IsSuccess);
        Assert.Equal(kind, result.Value.Kind);
        Assert.Equal(id, result.Value.YouTubeId);
        Assert.Equal(shown, result.Value.Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("rFZHOHl-L8A")]
    [InlineData("www.youtube.com/watch?v=rFZHOHl-L8A")] // no scheme
    [InlineData("ftp://youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("https://vimeo.com/123456")]
    [InlineData("https://www.youtube.com/@LofiGirl")]
    [InlineData("https://www.youtube.com/@LofiGirl/videos")]
    [InlineData("https://www.youtube.com/channel/" + UC)]
    [InlineData("https://www.youtube.com/c/LofiGirl/live")]
    [InlineData("https://www.youtube.com/shorts/rFZHOHl-L8A")]
    [InlineData("https://www.youtube.com/embed/rFZHOHl-L8A")]
    [InlineData("https://www.youtube-nocookie.com/embed/rFZHOHl-L8A")]
    [InlineData("https://youtube.com.evil.example/watch?v=rFZHOHl-L8A")]
    [InlineData("https://evil.example/youtube.com/watch?v=rFZHOHl-L8A")]
    [InlineData("https://youtube.com@evil.example/watch?v=rFZHOHl-L8A")]
    [InlineData("https://www.youtube.com:8443/watch?v=rFZHOHl-L8A")]
    [InlineData("https://www.youtube.com/watch?v=rFZHOHl-L8")]
    [InlineData("https://www.youtube.com/watch?v=rFZHOHl-L8AB")]
    [InlineData("https://www.youtube.com/watch?v=rFZHOHl.L8A")]
    [InlineData("https://www.youtube.com/watch")]
    [InlineData("https://www.youtube.com/playlist?list=")]
    [InlineData("https://www.youtube.com/@ab/live")]
    [InlineData("https://youtu.be/")]
    [InlineData("https://youtu.be/rFZHOHl-L8A/extra")]
    public void Should_FailInvalidYouTubeUrl_When_AddressIsNotAccepted(string? url)
    {
        var result = CustomAmbiance.Create(url, null);

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidYouTubeUrl, result.Error);
    }

    [Fact]
    public void Should_FailInvalidYouTubeUrl_When_AddressIsLongerThan500Characters()
    {
        const string prefix = "https://www.youtube.com/watch?v=rFZHOHl-L8A&x=";

        var atLimit = CustomAmbiance.Create(prefix + new string('a', CustomAmbiance.MaxUrlLength - prefix.Length), null);
        var overLimit = CustomAmbiance.Create(prefix + new string('a', CustomAmbiance.MaxUrlLength + 1 - prefix.Length), null);

        Assert.True(atLimit.IsSuccess);
        Assert.True(overLimit.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidYouTubeUrl, overLimit.Error);
    }

    [Theory]
    [InlineData("Ma radio du matin", "Ma radio du matin")]
    [InlineData("  Ma   radio  ", "Ma radio")]
    [InlineData("Caf\u00E9 \u2615", "Caf\u00E9 \u2615")]
    [InlineData("\U0001F468\u200D\U0001F4BB Focus", "\U0001F468\u200D\U0001F4BB Focus")]
    [InlineData("\u6771\u4EAC\u306E\u591C", "\u6771\u4EAC\u306E\u591C")]
    [InlineData("e\u0301te\u0301", "\u00E9t\u00E9")]
    [InlineData("\uD55C\uAD6D\uC5B4", "\uD55C\uAD6D\uC5B4")]
    [InlineData("\u2615\uFE0F", "\u2615\uFE0F")]
    [InlineData("a\u200D", "a\u200D")]
    public void Should_KeepNormalizedLabel_When_LabelIsValid(string label, string expected)
    {
        var result = CustomAmbiance.Create(ValidUrl, label);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Label);
    }

    [Theory]
    [InlineData("\u3164")]
    [InlineData("\u115F")]
    [InlineData("\u1160")]
    [InlineData("\uFFA0")]
    [InlineData("\u2800")]
    [InlineData("\u034F")]
    [InlineData("a\u3164b")]
    [InlineData("a\u115Fb")]
    [InlineData("a\u1160b")]
    [InlineData("a\uFFA0b")]
    [InlineData("a\u2800b")]
    [InlineData("a\u034Fb")]
    [InlineData("\uFFFC")]
    [InlineData("\U0001D159")]
    [InlineData("a\uFFFCb")]
    [InlineData("a\U0001D159b")]
    public void Should_FailInvalidAmbianceLabel_When_LabelHasBlankFillerCharacter(string label)
    {
        var result = CustomAmbiance.Create(ValidUrl, label);

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidAmbianceLabel, result.Error);
    }

    [Theory]
    [InlineData("\u200D")]
    [InlineData("\u200D\u200D")]
    [InlineData(" \u200D ")]
    [InlineData("\uFE0F")]
    [InlineData("\uFE0F\uFE0F")]
    [InlineData("\u180B")]
    [InlineData("\U000E0100")]
    [InlineData("\u0301")]
    [InlineData("\u20DD")]
    [InlineData("\u200D\uFE0F\u0301")]
    public void Should_FailInvalidAmbianceLabel_When_LabelHasNoVisibleCharacter(string label)
    {
        var result = CustomAmbiance.Create(ValidUrl, label);

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidAmbianceLabel, result.Error);
    }

    [Fact]
    public void Should_FailInvalidAmbianceLabel_When_LabelHasNoVisibleCharacterAndIsTooLong()
    {
        var result = CustomAmbiance.Create(ValidUrl, new string('\u200D', CustomAmbiance.MaxLabelLength + 1));

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidAmbianceLabel, result.Error);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    [InlineData(CustomAmbiance.MaxYouTubeIdLength, true)]
    [InlineData(CustomAmbiance.MaxYouTubeIdLength + 1, false)]
    public void Should_EnforcePlaylistIdLength_When_PlaylistIdIsAtTheBounds(int length, bool accepted)
    {
        var id = new string('a', length);

        var result = CustomAmbiance.Create("https://www.youtube.com/playlist?list=" + id, null);

        if (accepted)
        {
            Assert.True(result.IsSuccess);
            Assert.Equal(CustomAmbianceKind.Playlist, result.Value.Kind);
            Assert.Equal(id, result.Value.YouTubeId);
        }
        else
        {
            Assert.True(result.IsFailure);
            Assert.Equal(CommunityErrors.Community.InvalidYouTubeUrl, result.Error);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Should_StoreNoLabel_When_LabelIsEmpty(string? label)
    {
        var result = CustomAmbiance.Create(ValidUrl, label);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Label);
    }

    [Fact]
    public void Should_AcceptLabel_When_LabelHas40Characters()
    {
        var label = new string('a', CustomAmbiance.MaxLabelLength);

        var result = CustomAmbiance.Create(ValidUrl, label);

        Assert.True(result.IsSuccess);
        Assert.Equal(label, result.Value.Label);
    }

    [Fact]
    public void Should_FailAmbianceLabelTooLong_When_LabelHas41Characters()
    {
        var result = CustomAmbiance.Create(ValidUrl, new string('a', CustomAmbiance.MaxLabelLength + 1));

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.AmbianceLabelTooLong, result.Error);
    }

    [Theory]
    [InlineData("a\tb")]
    [InlineData("a\nb")]
    [InlineData("a\u200Bb")]
    [InlineData("a\u200Eb")]
    [InlineData("a\u202Eb")]
    [InlineData("a\u2066b")]
    [InlineData("a\uFEFFb")]
    [InlineData("a\u2028b")]
    [InlineData("a\uE000b")]
    [InlineData("a\U000E0041b")]
    public void Should_FailInvalidAmbianceLabel_When_LabelHasHiddenCharacter(string label)
    {
        var result = CustomAmbiance.Create(ValidUrl, label);

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidAmbianceLabel, result.Error);
    }

    // A lone surrogate cannot go through InlineData: xUnit serializes it as a replacement character.
    [Fact]
    public void Should_FailInvalidAmbianceLabel_When_LabelHasLoneSurrogate()
    {
        var result = CustomAmbiance.Create(ValidUrl, "a\uD800b");

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidAmbianceLabel, result.Error);
    }

    [Fact]
    public void Should_FailInvalidYouTubeUrl_When_AddressAndLabelAreBothInvalid()
    {
        var result = CustomAmbiance.Create("https://vimeo.com/123456", "a\tb");

        Assert.True(result.IsFailure);
        Assert.Equal(CommunityErrors.Community.InvalidYouTubeUrl, result.Error);
    }

    [Fact]
    public void Should_RebuildAddress_When_Restored()
    {
        var channel = CustomAmbiance.Restore(CustomAmbianceKind.ChannelLive, "@LofiGirl", null);
        var playlist = CustomAmbiance.Restore(CustomAmbianceKind.Playlist, PL, "x");

        Assert.Equal("https://www.youtube.com/@LofiGirl/live", channel.Url);
        Assert.Equal("x", playlist.Label);
    }
}
