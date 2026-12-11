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
    public async Task Should_OfferOnlyAucuneAndMonLienYouTube_When_MemberOpensSettingsWithEmptyCatalogue()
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

        // Nothing but "Aucune" and, last, "Mon lien YouTube" (always offered, whatever the catalogue holds).
        var options = cut.Find("select#mydesk-ambiance").QuerySelectorAll("option");
        Assert.Equal(2, options.Length);
        Assert.Equal("Aucune", options[0].TextContent.Trim());
        Assert.Equal("", options[0].GetAttribute("value"));
        Assert.Equal("Mon lien YouTube", options[1].TextContent.Trim());
        Assert.Equal("custom", options[1].GetAttribute("value"));
    }

    [Fact]
    public async Task Should_OfferAmbiancesGroupedByCategory_When_MemberOpensSettingsWithCatalogue()
    {
        UseFrenchCulture();

        // Served out of component order, and without any JazzBlues entry: no group must be produced for it.
        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = new CommunityMembershipDto(
                IsMember: true, Name: "tomtom", NameSource: "Chosen", AvatarUrl: null,
                GitHubLogin: null, GitHubLoginAvailable: false, PresenceConsented: true, AmbianceCode: null),
            [AmbiancesPath] = new[]
            {
                new AmbianceDto("focus-one", "Focus One", "RelaxFocus", "https://example.test/focus-one"),
                new AmbianceDto("lofi-a", "Lofi A", "Lofi", "https://example.test/lofi-a"),
                new AmbianceDto("classic-a", "Classic A", "Classical", "https://example.test/classic-a"),
                new AmbianceDto("lofi-b", "Lofi B", "Lofi", "https://example.test/lofi-b"),
            },
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };

        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();

        await cut.WaitForAssertionAsync(() =>
        {
            Assert.False(cut.Find("select#mydesk-ambiance").HasAttribute("disabled"));
        }, TimeSpan.FromSeconds(5));

        var select = cut.Find("select#mydesk-ambiance");

        // "Aucune" comes first, outside any group.
        var first = select.Children[0];
        Assert.Equal("OPTION", first.TagName);
        Assert.Equal("Aucune", first.TextContent.Trim());
        Assert.Equal("", first.GetAttribute("value"));

        // Groups follow the component order (Lofi, Classical, RelaxFocus); JazzBlues is empty so it is absent.
        var groups = select.QuerySelectorAll("optgroup").ToList();
        Assert.Equal(["Lofi", "Classique", "Relaxation et focus"], groups.Select(g => g.GetAttribute("label")));
        Assert.Equal(6, select.QuerySelectorAll("option").Length); // "Aucune" + the 4 served ambiances + "Mon lien YouTube"

        static (string? Value, string Text)[] OptionsOf(AngleSharp.Dom.IElement group) =>
            group.QuerySelectorAll("option").Select(o => (o.GetAttribute("value"), o.TextContent.Trim())).ToArray();

        Assert.Equal([("lofi-a", "Lofi A"), ("lofi-b", "Lofi B")], OptionsOf(groups[0]));
        Assert.Equal([("classic-a", "Classic A")], OptionsOf(groups[1]));
        Assert.Equal([("focus-one", "Focus One")], OptionsOf(groups[2]));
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

    [Fact]
    public async Task Should_ShowLinkFieldsWithoutSaving_When_MemberPicksMonLienYouTube()
    {
        UseFrenchCulture();

        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = Member(),
            [AmbiancesPath] = Catalogue,
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();
        await WaitForListAsync(cut);

        // The fields are not there as long as the choice is not "Mon lien YouTube".
        Assert.Empty(cut.FindAll("input#mydesk-url"));

        cut.Find("select#mydesk-ambiance").Change("custom");

        Assert.NotNull(cut.Find("input#mydesk-url"));
        Assert.NotNull(cut.Find("input#mydesk-label"));
        Assert.Equal("Enregistrer", cut.Find("button#mydesk-save").TextContent.Trim());
        Assert.Equal("Adresse YouTube", cut.Find("label[for='mydesk-url']").TextContent.Trim());
        Assert.Equal("Nom affiché", cut.Find("label[for='mydesk-label']").TextContent.Trim());

        // Choosing the entry sends nothing: only "Enregistrer" does.
        Assert.Empty(handler.PutBodies);

        // "Mon lien YouTube" is the last entry, outside any group.
        var select = cut.Find("select#mydesk-ambiance");
        var last = select.Children[^1];
        Assert.Equal("OPTION", last.TagName);
        Assert.Equal("custom", last.GetAttribute("value"));
        Assert.Equal("Mon lien YouTube", last.TextContent.Trim());
    }

    [Fact]
    public async Task Should_SaveLinkAndShowRewrittenAddress_When_MemberSavesValidLink()
    {
        UseFrenchCulture();

        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = Member(),
            [AmbiancesPath] = Catalogue,
        })
        {
            // What the server stores and returns once the link is saved: the rewritten address.
            MembershipAfterPut = Member(customUrl: "https://www.youtube.com/watch?v=rFZHOHl-L8A", customLabel: "Ma radio"),
        };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();
        await WaitForListAsync(cut);

        cut.Find("select#mydesk-ambiance").Change("custom");
        cut.Find("input#mydesk-url").Input("https://youtu.be/rFZHOHl-L8A?si=x");
        cut.Find("input#mydesk-label").Input("Ma radio");
        cut.Find("button#mydesk-save").Click();

        await cut.WaitForAssertionAsync(() =>
            Assert.Equal("Ambiance enregistrée.", cut.Find("div.kf-mydesk__status").TextContent.Trim()), TimeSpan.FromSeconds(5));

        var body = Assert.Single(handler.PutBodies);
        Assert.Equal("""{"url":"https://youtu.be/rFZHOHl-L8A?si=x","label":"Ma radio"}""", body);

        // The membership was read again: the field shows the address as the server keeps it.
        Assert.Equal("https://www.youtube.com/watch?v=rFZHOHl-L8A", cut.Find("input#mydesk-url").GetAttribute("value"));
        Assert.Equal("Ma radio", cut.Find("input#mydesk-label").GetAttribute("value"));
        Assert.Null(cut.Find("input#mydesk-url").GetAttribute("aria-invalid"));
    }

    [Fact]
    public async Task Should_ShowInvalidUrlMessage_When_ServerRefusesAddress()
    {
        UseFrenchCulture();

        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = Member(),
            [AmbiancesPath] = Catalogue,
        })
        {
            PutStatus = HttpStatusCode.BadRequest,
            PutResponseBody = new { error = "Not a YouTube address.", code = "invalid-youtube-url" },
        };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();
        await WaitForListAsync(cut);

        cut.Find("select#mydesk-ambiance").Change("custom");
        cut.Find("input#mydesk-url").Input("https://example.test/video");
        cut.Find("button#mydesk-save").Click();

        const string expected =
            "Adresse non reconnue : colle le lien d'une vidéo, d'une playlist ou du direct d'une chaîne YouTube.";
        await cut.WaitForAssertionAsync(() =>
            Assert.Equal(expected, cut.Find("div.kf-mydesk__status").TextContent.Trim()), TimeSpan.FromSeconds(5));

        Assert.Equal("true", cut.Find("input#mydesk-url").GetAttribute("aria-invalid"));
        Assert.Null(cut.Find("input#mydesk-label").GetAttribute("aria-invalid"));
        // What was typed is kept, to be corrected.
        Assert.Equal("https://example.test/video", cut.Find("input#mydesk-url").GetAttribute("value"));
    }

    [Fact]
    public async Task Should_OpenOnMonLienYouTube_When_MemberHasSavedLink()
    {
        UseFrenchCulture();

        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = Member(customUrl: "https://www.youtube.com/watch?v=rFZHOHl-L8A", customLabel: "Ma radio"),
            [AmbiancesPath] = Catalogue,
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();
        await WaitForListAsync(cut);

        Assert.Equal("custom", cut.Find("select#mydesk-ambiance").GetAttribute("value"));
        Assert.Equal("https://www.youtube.com/watch?v=rFZHOHl-L8A", cut.Find("input#mydesk-url").GetAttribute("value"));
        Assert.Equal("Ma radio", cut.Find("input#mydesk-label").GetAttribute("value"));
    }

    [Fact]
    public async Task Should_SaveCatalogueCodeAndHideLinkFields_When_MemberLeavesSavedLinkForCatalogueEntry()
    {
        UseFrenchCulture();

        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = Member(customUrl: "https://www.youtube.com/watch?v=rFZHOHl-L8A", customLabel: "Ma radio"),
            [AmbiancesPath] = Catalogue,
        })
        {
            // What the server returns once a catalogue entry is chosen: the saved link is gone.
            MembershipAfterPut = Member() with { AmbianceCode = "lofi-a" },
        };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        await using var context = CreateContext(http);

        var cut = context.Render<CommunitySettingsSection>();
        await WaitForListAsync(cut);
        Assert.NotNull(cut.Find("input#mydesk-url"));

        cut.Find("select#mydesk-ambiance").Change("lofi-a");

        await cut.WaitForAssertionAsync(() =>
            Assert.Equal("Ambiance enregistrée.", cut.Find("div.kf-mydesk__status").TextContent.Trim()), TimeSpan.FromSeconds(5));

        var body = Assert.Single(handler.PutBodies);
        Assert.Equal("""{"code":"lofi-a"}""", body);
        Assert.Empty(cut.FindAll("input#mydesk-url"));
        Assert.Empty(cut.FindAll("input#mydesk-label"));
    }

    [Fact]
    public async Task Should_KeepLinkBeingTyped_When_ParentPassesMembershipAfterSave()
    {
        UseFrenchCulture();

        var before = Member();
        var saved = Member(customUrl: "https://www.youtube.com/watch?v=rFZHOHl-L8A", customLabel: "Ma radio");
        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = before,
            [AmbiancesPath] = Catalogue,
        })
        {
            MembershipAfterPut = saved,
        };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        await using var context = CreateContext(http);

        var cut = context.Render<MyDeskSettingsSection>(p => p.Add(x => x.Membership, before));
        await cut.WaitForAssertionAsync(() => Assert.False(cut.Find("select#mydesk-ambiance").HasAttribute("disabled")),
            TimeSpan.FromSeconds(5));

        // Link A is saved, then link B is being typed.
        cut.Find("select#mydesk-ambiance").Change("custom");
        cut.Find("input#mydesk-url").Input("https://youtu.be/rFZHOHl-L8A");
        cut.Find("input#mydesk-label").Input("Ma radio");
        cut.Find("button#mydesk-save").Click();
        await cut.WaitForAssertionAsync(() =>
            Assert.Equal("Ambiance enregistrée.", cut.Find("div.kf-mydesk__status").TextContent.Trim()), TimeSpan.FromSeconds(5));
        cut.Find("input#mydesk-url").Input("https://youtu.be/other");
        cut.Find("input#mydesk-label").Input("Autre");

        // The parent re-renders with the membership it held before the save, then with the one it read again
        // (after a change of name, say): neither resets what is being typed.
        cut.Render(p => p.Add(x => x.Membership, before));
        cut.Render(p => p.Add(x => x.Membership, saved with { Name = "renard" }));

        Assert.Equal("custom", cut.Find("select#mydesk-ambiance").GetAttribute("value"));
        Assert.Equal("https://youtu.be/other", cut.Find("input#mydesk-url").GetAttribute("value"));
        Assert.Equal("Autre", cut.Find("input#mydesk-label").GetAttribute("value"));
    }

    [Fact]
    public async Task Should_ShowStoredAmbiance_When_ParentPassesAmbianceChangedElsewhere()
    {
        UseFrenchCulture();

        var before = Member(customUrl: "https://www.youtube.com/watch?v=rFZHOHl-L8A", customLabel: "Ma radio");
        var handler = new RoutingHandler(new Dictionary<string, object>
        {
            [MembershipPath] = before,
            [AmbiancesPath] = Catalogue,
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        await using var context = CreateContext(http);

        var cut = context.Render<MyDeskSettingsSection>(p => p.Add(x => x.Membership, before));
        await cut.WaitForAssertionAsync(() => Assert.False(cut.Find("select#mydesk-ambiance").HasAttribute("disabled")),
            TimeSpan.FromSeconds(5));
        cut.Find("input#mydesk-url").Input("https://youtu.be/other");

        // Chosen from another tab: the form follows what is really stored.
        cut.Render(p => p.Add(x => x.Membership, Member() with { AmbianceCode = "lofi-a" }));

        Assert.Equal("lofi-a", cut.Find("select#mydesk-ambiance").GetAttribute("value"));
        Assert.Empty(cut.FindAll("input#mydesk-url"));
    }

    private static readonly AmbianceDto[] Catalogue =
    [
        new AmbianceDto("lofi-a", "Lofi A", "Lofi", "https://example.test/lofi-a"),
    ];

    private static CommunityMembershipDto Member(string? customUrl = null, string? customLabel = null) => new(
        IsMember: true, Name: "tomtom", NameSource: "Chosen", AvatarUrl: null,
        GitHubLogin: null, GitHubLoginAvailable: false, PresenceConsented: true, AmbianceCode: null,
        CustomAmbianceUrl: customUrl, CustomAmbianceLabel: customLabel);

    private static Task WaitForListAsync(IRenderedComponent<CommunitySettingsSection> cut) =>
        cut.WaitForAssertionAsync(() => Assert.False(cut.Find("select#mydesk-ambiance").HasAttribute("disabled")),
            TimeSpan.FromSeconds(5));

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

    /// <summary>
    /// Answers the known paths with their JSON body and records them; anything else is a 404. A PUT to the ambiance
    /// route is answered with <see cref="PutStatus"/> (and <see cref="PutResponseBody"/>), its body is kept, and after
    /// a successful one the membership served is <see cref="MembershipAfterPut"/> (when set).
    /// </summary>
    private sealed class RoutingHandler(IReadOnlyDictionary<string, object> bodies) : HttpMessageHandler
    {
        private const string AmbiancePutPath = MembershipPath + "/ambiance";

        // Same serializer defaults as ReadFromJsonAsync in the client (camelCase, case-insensitive).
        private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

        private readonly List<string> _served = [];
        private readonly List<string> _putBodies = [];
        private bool _saved;

        public IReadOnlyList<string> Served => _served;

        /// <summary>The bodies received by PUT membership/ambiance, as sent.</summary>
        public IReadOnlyList<string> PutBodies => _putBodies;

        public HttpStatusCode PutStatus { get; init; } = HttpStatusCode.NoContent;

        public object? PutResponseBody { get; init; }

        public object? MembershipAfterPut { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;

            if (request.Method == HttpMethod.Put && path == AmbiancePutPath)
            {
                var sent = await request.Content!.ReadAsStringAsync(cancellationToken);
                lock (_putBodies)
                    _putBodies.Add(sent);

                var response = new HttpResponseMessage(PutStatus);
                if (PutResponseBody is not null)
                    response.Content = JsonContent.Create(PutResponseBody, PutResponseBody.GetType(), options: WebJson);
                if (PutStatus == HttpStatusCode.NoContent)
                    _saved = true;
                return response;
            }

            if (!bodies.TryGetValue(path, out var body))
                return new HttpResponseMessage(HttpStatusCode.NotFound);

            if (_saved && path == MembershipPath && MembershipAfterPut is not null)
                body = MembershipAfterPut;

            lock (_served)
                _served.Add(path);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(body, body.GetType(), options: WebJson),
            };
        }
    }
}
