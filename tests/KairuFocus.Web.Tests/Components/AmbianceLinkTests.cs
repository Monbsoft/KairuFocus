using System.Globalization;
using Bunit;
using KairuFocus.Web.Components;
using KairuFocus.Web.Helpers;
using KairuFocus.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace KairuFocus.Web.Tests.Components;

/// <summary>The "Ambiance : ..." link of a desk, rendered with the real French resources.</summary>
public sealed class AmbianceLinkTests
{
    private const string Address = "https://www.youtube.com/watch?v=rFZHOHl-L8A";

    [Fact]
    public async Task Should_ShowVideoYouTube_When_LinkHasNoName()
    {
        UseFrenchCulture();
        await using var context = CreateContext();

        var cut = context.Render<AmbianceLink>(parameters => parameters
            .Add(p => p.Ambiance, new AmbianceDto("custom", "", "Custom", Address))
            .Add(p => p.HostName, "nora"));

        var link = cut.Find("a.kf-ambiance__link");
        Assert.Equal("Vidéo YouTube", cut.Find(".kf-ambiance__name").TextContent.Trim());
        Assert.Contains("Vidéo YouTube", link.GetAttribute("aria-label"));
        Assert.Contains("nora", link.GetAttribute("aria-label"));
        Assert.Equal(Address, link.GetAttribute("href"));
        Assert.Equal("Vidéo YouTube", link.GetAttribute("title"));
        Assert.Equal("_blank", link.GetAttribute("target"));
        Assert.Equal("noopener noreferrer", link.GetAttribute("rel"));
    }

    [Fact]
    public async Task Should_ShowVideoYouTube_When_LinkNameIsBlank()
    {
        UseFrenchCulture();
        await using var context = CreateContext();

        var cut = context.Render<AmbianceLink>(parameters => parameters
            .Add(p => p.Ambiance, new AmbianceDto("custom", "   ", "Custom", Address))
            .Add(p => p.HostName, "nora"));

        Assert.Equal("Vidéo YouTube", cut.Find(".kf-ambiance__name").TextContent.Trim());
        Assert.Contains("Vidéo YouTube", cut.Find("a.kf-ambiance__link").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Should_ShowTypedName_When_LinkHasAName()
    {
        UseFrenchCulture();
        await using var context = CreateContext();

        var cut = context.Render<AmbianceLink>(parameters => parameters
            .Add(p => p.Ambiance, new AmbianceDto("custom", "Ma radio", "Custom", Address))
            .Add(p => p.HostName, "nora"));

        var link = cut.Find("a.kf-ambiance__link");
        Assert.Equal("Ma radio", cut.Find(".kf-ambiance__name").TextContent.Trim());
        Assert.Contains("Ma radio", link.GetAttribute("aria-label"));
        Assert.Equal("Ma radio", link.GetAttribute("title"));
        Assert.DoesNotContain("Vidéo YouTube", link.GetAttribute("aria-label"));
        Assert.DoesNotContain("Vidéo YouTube", cut.Markup);
    }

    [Theory]
    [InlineData("Custom", true)]
    [InlineData("Classical", false)]
    public async Task Should_CutOnlyCustomName_When_NameIsRendered(string category, bool cut)
    {
        UseFrenchCulture();
        await using var context = CreateContext();

        var rendered = context.Render<AmbianceLink>(parameters => parameters
            .Add(p => p.Ambiance, new AmbianceDto("x", "Serenity Anime Café — Study & Work with Me", category, Address))
            .Add(p => p.HostName, "nora"));

        Assert.Equal(cut, rendered.Find(".kf-ambiance__name").ClassList.Contains("kf-ambiance__name--custom"));
    }

    // The culture is an AsyncLocal: setting it here does not leak into the other tests.
    private static void UseFrenchCulture()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr");
        CultureInfo.CurrentUICulture = new CultureInfo("fr");
    }

    private static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.Services.AddLocalization();
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddScoped<CommunityFormatter>();
        return context;
    }
}
