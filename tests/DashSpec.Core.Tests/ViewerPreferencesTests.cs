using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>dash/presentation/viewer-local-overrides: the viewer's saved layer — read, set, reset, limits.</summary>
public sealed class ViewerPreferencesTests
{
    private static readonly IReadOnlyList<ViewerPropertyDeclaration> Declarations =
    [
        ViewerPropertyDeclaration.Integer("visible_rows", 1, 200),
        ViewerPropertyDeclaration.Flag("grid_lines"),
    ];

    private sealed class FakeWriter : IViewerCookieWriter
    {
        public Dictionary<string, string> Cookies { get; } = [];

        public Task WriteAsync(string name, string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                Cookies.Remove(name);
            }
            else
            {
                Cookies[name] = value;
            }

            return Task.CompletedTask;
        }
    }

    private static CardDefinition Heatmap(string id = "peak", string? rows = null) =>
        CardTestData.Create(
            id,
            id,
            new DiagramDefinition("heatmap", new Dictionary<string, string>(), null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            BoundFilters: [],
            LocalFilters: [],
            Presentation: rows is null
                ? null
                : new PresentationBlock(null, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["visible_rows"] = rows }));

    [Fact]
    public async Task Saved_value_is_applied_to_that_card_only()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);

        var result = await prefs.SetAsync("entry", "peak", "visible_rows", "25");

        Assert.Equal(ViewerSetOutcome.Saved, result);
        Assert.Equal(25, MatrixPresentation.FromCard(prefs.Apply("entry", Heatmap("peak", "6"))).VisibleRows);
        Assert.Equal(6, MatrixPresentation.FromCard(prefs.Apply("entry", Heatmap("other", "6"))).VisibleRows);
        Assert.Equal(6, MatrixPresentation.FromCard(prefs.Apply("another-entry", Heatmap("peak", "6"))).VisibleRows);
    }

    [Fact]
    public async Task Saving_writes_the_cards_cookie()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);

        await prefs.SetAsync("entry", "peak", "visible_rows", "25");

        var name = ViewerPreferenceCookies.Name("entry", "peak");
        Assert.True(writer.Cookies.ContainsKey(name));
        Assert.True(ViewerPreferenceCookies.TryDecode(writer.Cookies[name], out var layer));
        Assert.Equal("25", layer["visible_rows"]);
    }

    [Fact]
    public async Task Rejected_value_is_not_saved_and_nothing_is_written()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);

        Assert.Equal(ViewerSetOutcome.Rejected, await prefs.SetAsync("entry", "peak", "visible_rows", "-3"));
        Assert.Equal(ViewerSetOutcome.Rejected, await prefs.SetAsync("entry", "peak", "nonsense", "1"));

        Assert.Empty(writer.Cookies);
        Assert.Empty(prefs.LayerFor("entry", "peak"));
    }

    [Fact]
    public async Task Clearing_one_property_returns_the_authored_value_and_drops_an_empty_cookie()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);
        await prefs.SetAsync("entry", "peak", "visible_rows", "25");

        await prefs.SetAsync("entry", "peak", "visible_rows", null);

        Assert.Equal(6, MatrixPresentation.FromCard(prefs.Apply("entry", Heatmap("peak", "6"))).VisibleRows);
        Assert.Empty(writer.Cookies);
    }

    [Fact]
    public async Task Reset_card_and_reset_entry()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);
        await prefs.SetAsync("entry", "a", "visible_rows", "5");
        await prefs.SetAsync("entry", "b", "visible_rows", "6");
        await prefs.SetAsync("other", "a", "visible_rows", "7");

        await prefs.ResetCardAsync("entry", "a");
        Assert.Empty(prefs.LayerFor("entry", "a"));
        Assert.Equal("6", prefs.LayerFor("entry", "b")["visible_rows"]);

        await prefs.ResetEntryAsync("entry");
        Assert.Empty(prefs.LayerFor("entry", "b"));
        Assert.Equal("7", prefs.LayerFor("other", "a")["visible_rows"]);
        Assert.Single(writer.Cookies);
    }

    [Fact]
    public void Layer_is_seeded_from_the_request_cookies_and_junk_is_ignored()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());

        prefs.Seed(new Dictionary<string, string>
        {
            [ViewerPreferenceCookies.Name("entry", "peak")] = ViewerPreferenceCookies.Encode(
                new Dictionary<string, string> { ["visible_rows"] = "12", ["nonsense"] = "1" }),
            ["dashspec_color_scheme"] = "dark",
            [ViewerPreferenceCookies.Prefix + "zz"] = "broken",
        });

        Assert.Equal(12, MatrixPresentation.FromCard(prefs.Apply("entry", Heatmap("peak", "6"))).VisibleRows);
        Assert.Equal("12", prefs.LayerFor("entry", "peak")["visible_rows"]);
    }

    [Fact]
    public async Task Oversize_layer_is_refused_with_a_message_not_truncated()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(
            [ViewerPropertyDeclaration.Choice("colors", new string('x', 5000))],
            writer);

        var result = await prefs.SetAsync("entry", "peak", "colors", new string('x', 5000));

        Assert.Equal(ViewerSetOutcome.TooLarge, result);
        Assert.Empty(writer.Cookies);
        Assert.Empty(prefs.LayerFor("entry", "peak"));
    }

    [Fact]
    public async Task Changes_are_announced()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        var count = 0;
        prefs.Changed += () => count++;

        await prefs.SetAsync("entry", "peak", "visible_rows", "25");
        await prefs.ResetCardAsync("entry", "peak");

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task A_card_without_a_saved_layer_is_returned_as_is()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        var card = Heatmap("peak", "6");

        Assert.Same(card, prefs.Apply("entry", card));
        await prefs.SetAsync("entry", "peak", "visible_rows", "25");
        await prefs.ResetCardAsync("entry", "peak");
        Assert.Same(card, prefs.Apply("entry", card));
    }

    [Fact]
    public async Task All_lists_every_saved_layer_for_the_settings_panel()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        await prefs.SetAsync("entry", "a", "visible_rows", "5");
        await prefs.SetAsync("entry", "a", "grid_lines", "true");
        await prefs.SetAsync("other", "b", "visible_rows", "7");

        var all = prefs.All();

        Assert.Equal(2, all.Count);
        Assert.Equal(2, all.Single(l => l.EntryId == "entry" && l.CardId == "a").Values.Count);
        Assert.Equal("7", all.Single(l => l.EntryId == "other").Values["visible_rows"]);
    }

    [Fact]
    public async Task Reset_all_clears_every_layer_and_every_cookie()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);
        await prefs.SetAsync("entry", "a", "visible_rows", "5");
        await prefs.SetAsync("other", "b", "visible_rows", "7");

        await prefs.ResetAllAsync();

        Assert.Empty(prefs.All());
        Assert.Empty(writer.Cookies);
    }

    [Fact]
    public async Task Card_change_event_names_the_card()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        var seen = new List<(string, string)>();
        prefs.CardChanged += (entry, card) => seen.Add((entry, card));

        await prefs.SetAsync("entry", "peak", "visible_rows", "25");
        await prefs.SetAsync("entry", "peak", "visible_rows", "bad");
        await prefs.ResetCardAsync("entry", "peak");

        Assert.Equal([("entry", "peak"), ("entry", "peak")], seen);
    }
}