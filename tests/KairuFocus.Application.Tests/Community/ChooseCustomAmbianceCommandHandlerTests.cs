using KairuFocus.Application.Community.Commands.ChooseCustomAmbiance;
using KairuFocus.Domain.Identity;
using CommunityErrors = KairuFocus.Domain.Community.DomainErrors;

namespace KairuFocus.Application.Tests.Community;

public sealed class ChooseCustomAmbianceCommandHandlerTests
{
    private readonly FakeMemberProfileRepository _profiles = new();
    private readonly UserId _me = UserId.New();
    private readonly ChooseCustomAmbianceCommandHandler _sut;

    public ChooseCustomAmbianceCommandHandlerTests() =>
        _sut = new ChooseCustomAmbianceCommandHandler(_profiles, new MembershipCurrentUser(_me));

    [Fact]
    public async Task Should_SaveLinkAndClearCode_When_LinkIsValid()
    {
        _profiles.Seed(_me, "bobby", ambianceCode: "test1");

        var result = await _sut.Handle(new ChooseCustomAmbianceCommand("https://youtu.be/rFZHOHl-L8A", "Ma radio"));

        Assert.True(result.IsSuccess);
        var stored = Assert.Single(_profiles.Stored);
        Assert.Null(stored.AmbianceCode);
        Assert.Equal("rFZHOHl-L8A", stored.CustomAmbianceYouTubeId);
        Assert.Equal("Ma radio", stored.CustomAmbianceLabel);
    }

    [Fact]
    public async Task Should_FailInvalidYouTubeUrlAndSaveNothing_When_LinkIsNotYouTube()
    {
        _profiles.Seed(_me, "bobby", ambianceCode: "test1");

        var result = await _sut.Handle(new ChooseCustomAmbianceCommand("https://vimeo.com/1", null));

        Assert.False(result.IsSuccess);
        Assert.Equal(CommunityErrors.Community.InvalidYouTubeUrl, result.Error);
        Assert.Equal(0, _profiles.TryUpdateCallCount);
        Assert.Equal("test1", Assert.Single(_profiles.Stored).AmbianceCode);
    }

    [Fact]
    public async Task Should_FailAmbianceLabelTooLongAndSaveNothing_When_LabelHas41Characters()
    {
        _profiles.Seed(_me, "bobby", ambianceCode: "test1");

        var result = await _sut.Handle(new ChooseCustomAmbianceCommand("https://youtu.be/rFZHOHl-L8A", new string('a', 41)));

        Assert.False(result.IsSuccess);
        Assert.Equal(CommunityErrors.Community.AmbianceLabelTooLong, result.Error);
        Assert.Equal(0, _profiles.TryUpdateCallCount);
    }

    [Fact]
    public async Task Should_FailNotMember_When_ChoosingLinkWithoutProfile()
    {
        var result = await _sut.Handle(new ChooseCustomAmbianceCommand("https://youtu.be/rFZHOHl-L8A", null));

        Assert.False(result.IsSuccess);
        Assert.Equal(CommunityErrors.Community.NotMember, result.Error);
    }
}
