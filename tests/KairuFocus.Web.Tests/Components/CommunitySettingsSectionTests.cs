using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bunit;
using KairuFocus.Web.Components;
using KairuFocus.Web.Helpers;
using KairuFocus.Web.Services;
using Microsoft.Extensions.DependencyInjection;

namespace KairuFocus.Web.Tests.Components;

/// <summary>
/// The community section of the settings, rendered with the real API client (on a fake HTTP handler) and the real
/// French resources.
/// </summary>
public sealed class CommunitySettingsSectionTests
{
    private const string MembershipPath = "/api/community/membership";
    private const string AmbiancesPath = "/api/community/ambiances";

    [Fact]
    public async Task Should_OfferOnlyAucune_When_MemberOpensSettingsWithEmptyCatalogue()
    {
        UseFrenchCulture();

        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = new CommunityMembershipDto(
                IsMember: true, Name: "tomtom", NameSource: "Chosen", AvatarUrl: null,
                GitHubLogin: null, GitHubLoginAvailable: false, PresenceConsented: true, AmbianceCode: null),
            [AmbiancesPath] = Array.Empty<AmbianceDto>(),
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };

        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();

        // The list stays disabled until the catalogue is read.
        await cut.WaitForAssertionAsync(() =>
        {
            var select = cut.Find("select#mydesk-ambiance");
            Assert.False(select.HasAttribute("disabled"));
        }, TimeSpan.FromSeconds(5));

        // An unreadable catalogue renders the same way as an empty one: make sure the empty one was really served.
        Assert.Contains(AmbiancesPath, handler.Served);

        var label = cut.Find("label[for='mydesk-ambiance']");
        Assert.Equal("Ambiance de mon bureau", label.TextContent.Trim());

        var options = cut.Find("select#mydesk-ambiance").QuerySelectorAll("option");
        var only = Assert.Single(options);
        Assert.Equal("Aucune", only.TextContent.Trim());
        Assert.Equal("", only.GetAttribute("value"));
    }

    [Fact]
    public async Task Should_OfferNoAmbianceList_When_NonMemberOpensSettings()
    {
        UseFrenchCulture();

        // The catalogue is served (and empty): the missing list must come from the membership status, not the catalogue.
        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = new CommunityMembershipDto(
                IsMember: false, Name: null, NameSource: null, AvatarUrl: null,
                GitHubLogin: null, GitHubLoginAvailable: false),
            [AmbiancesPath] = Array.Empty<AmbianceDto>(),
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };

        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();

        await cut.WaitForAssertionAsync(() => cut.Find("h5#mydesk-title"), TimeSpan.FromSeconds(5));

        Assert.Equal("Mon bureau", cut.Find("h5#mydesk-title").TextContent.Trim());
        Assert.Empty(cut.FindAll("select#mydesk-ambiance"));
        Assert.Empty(cut.FindAll("label[for='mydesk-ambiance']"));

        var section = cut.Find("section[aria-labelledby='mydesk-title']");
        Assert.Contains("Active la communauté pour choisir l'ambiance de ton bureau.", section.TextContent);
        var join = section.QuerySelector("a[href='settings#communaute']");
        Assert.NotNull(join);
        Assert.Equal("Activer la communauté", join.TextContent.Trim());

        Assert.Contains(MembershipPath, handler.Served);
        Assert.DoesNotContain(AmbiancesPath, handler.Served);
    }

    // The culture is an AsyncLocal: setting it here does not leak into the other tests.
    private static void UseFrenchCulture()
    {
        CultureInfo.CurrentCulture = new CultureInfo("fr");
        CultureInfo.CurrentUICulture = new CultureInfo("fr");
    }

    private static BunitContext CreateContext(HttpClient http)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddLocalization();
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddScoped<CommunityFormatter>();
        context.Services.AddSingleton(new CommunityApiClient(http));
        return context;
    }

    /// <summary>Answers the known paths with their JSON body and records them; anything else is a 404.</summary>
    private sealed class RoutingHandler(IReadOnlyDictionary<string, object> bodies) : HttpMessageHandler
    {
        // Same serializer defaults as ReadFromJsonAsync in the client (camelCase, case-insensitive).
        private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

        private readonly List<string> _served = [];

        public IReadOnlyList<string> Served => _served;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (!bodies.TryGetValue(path, out var body))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            lock (_served)
                _served.Add(path);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(body, body.GetType(), options: WebJson),
            });
        }
    }
}
