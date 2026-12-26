using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>presentation/viewer/local-overrides: the viewer's saved layer per diagram kind/family.</summary>
public sealed class ViewerPreferencesTests
{
    private static readonly IReadOnlyList<ViewerPropertyDeclaration> Declarations =
    [
        ViewerPropertyDeclaration.Integer("visible_rows", 1, 200),
        ViewerPropertyDeclaration.Integer("height", 50, 2000),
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

    private static CardDefinition Heatmap(string id = "peak", string? rows = null, string? height = null)
    {
        var own = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (rows is not null)
        {
            own["visible_rows"] = rows;
        }

        if (height is not null)
        {
            own["height"] = height;
        }

        return CardTestData.Create(
            id,
            id,
            new DiagramDefinition("heatmap", new Dictionary<string, string>(), null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            BoundFilters: [],
            LocalFilters: [],
            Presentation: own.Count == 0 ? null : new PresentationBlock(null, own));
    }

    private static int? Rows(CardDefinition card) => MatrixPresentation.FromCard(card).VisibleRows;

    private static CardDefinition Viewed(ViewerPreferences prefs, CardDefinition card, string kind, string family)
    {
        if (prefs.LayerFor(family).Count == 0 && prefs.LayerFor(kind).Count == 0)
        {
            return card;
        }

        var effective = prefs.Resolve(card, null, kind, family);
        var block = new PresentationBlock(
            null,
            new Dictionary<string, string>(effective.Properties, StringComparer.OrdinalIgnoreCase));
        return card.WithPresentation(Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(block));
    }

    [Fact]
    public async Task Saved_value_applies_to_every_card_of_that_kind()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());

        Assert.Equal(ViewerSetOutcome.Saved, await prefs.SetAsync("heatmap", "visible_rows", "25"));

        Assert.Equal(25, Rows(Viewed(prefs, Heatmap("a", "6"), "heatmap", "matrix")));
        Assert.Equal(25, Rows(Viewed(prefs, Heatmap("b", "9"), "heatmap", "matrix")));
    }

    [Fact]
    public async Task Value_saved_for_another_kind_does_not_apply()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        await prefs.SetAsync("table", "visible_rows", "25");

        Assert.Equal(6, Rows(Viewed(prefs, Heatmap("a", "6"), "heatmap", "matrix")));
    }

    [Fact]
    public async Task Family_value_applies_and_kind_value_beats_it()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        await prefs.SetAsync("matrix", "visible_rows", "11");
        await prefs.SetAsync("matrix", "height", "400");

        var viaFamily = Viewed(prefs, Heatmap("a", "6", "300"), "heatmap", "matrix");
        Assert.Equal(11, Rows(viaFamily));
        Assert.Equal(400, MatrixPresentation.FromCard(viaFamily).HeightPx);

        await prefs.SetAsync("heatmap", "visible_rows", "30");
        var viaKind = Viewed(prefs, Heatmap("a", "6", "300"), "heatmap", "matrix");
        Assert.Equal(30, Rows(viaKind));
        Assert.Equal(400, MatrixPresentation.FromCard(viaKind).HeightPx);
    }

    [Fact]
    public async Task Saving_writes_the_targets_cookie()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);

        await prefs.SetAsync("heatmap", "visible_rows", "25");

        var name = ViewerPreferenceCookies.Name("heatmap");
        Assert.True(ViewerPreferenceCookies.TryDecode(writer.Cookies[name], out var layer));
        Assert.Equal("25", layer["visible_rows"]);
    }

    [Fact]
    public async Task Rejected_value_is_not_saved_and_nothing_is_written()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);

        Assert.Equal(ViewerSetOutcome.Rejected, await prefs.SetAsync("heatmap", "visible_rows", "-3"));
        Assert.Equal(ViewerSetOutcome.Rejected, await prefs.SetAsync("heatmap", "nonsense", "1"));

        Assert.Empty(writer.Cookies);
        Assert.Empty(prefs.LayerFor("heatmap"));
    }

    [Fact]
    public async Task Clearing_one_property_returns_the_authored_value_and_drops_an_empty_cookie()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);
        await prefs.SetAsync("heatmap", "visible_rows", "25");

        await prefs.SetAsync("heatmap", "visible_rows", null);

        Assert.Equal(6, Rows(Viewed(prefs, Heatmap("a", "6"), "heatmap", "matrix")));
        Assert.Empty(writer.Cookies);
    }

    [Fact]
    public async Task Reset_target_and_reset_all()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences(Declarations, writer);
        await prefs.SetAsync("heatmap", "visible_rows", "5");
        await prefs.SetAsync("table", "visible_rows", "6");

        await prefs.ResetTargetAsync("heatmap");
        Assert.Empty(prefs.LayerFor("heatmap"));
        Assert.Equal("6", prefs.LayerFor("table")["visible_rows"]);

        await prefs.ResetAllAsync();
        Assert.Empty(prefs.All());
        Assert.Empty(writer.Cookies);
    }

    [Fact]
    public void Layer_is_seeded_from_the_request_cookies_and_junk_is_ignored()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());

        prefs.Seed(new Dictionary<string, string>
        {
            [ViewerPreferenceCookies.Name("heatmap")] = ViewerPreferenceCookies.Encode(
                new Dictionary<string, string> { ["visible_rows"] = "12", ["nonsense"] = "1", ["height"] = "-5" }),
            ["dashspec_color_scheme"] = "dark",
            [ViewerPreferenceCookies.Prefix + "zz"] = "broken",
        });

        Assert.Equal(12, Rows(Viewed(prefs, Heatmap("a", "6"), "heatmap", "matrix")));
        Assert.Single(prefs.LayerFor("heatmap"));
    }

    [Fact]
    public async Task Oversize_layer_is_refused_not_truncated()
    {
        var writer = new FakeWriter();
        var prefs = new ViewerPreferences([ViewerPropertyDeclaration.Choice("colors", new string('x', 5000))], writer);

        Assert.Equal(ViewerSetOutcome.TooLarge, await prefs.SetAsync("heatmap", "colors", new string('x', 5000)));
        Assert.Empty(writer.Cookies);
    }

    [Fact]
    public async Task Changes_are_announced_with_the_target()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        var seen = new List<string>();
        prefs.TargetChanged += seen.Add;

        await prefs.SetAsync("heatmap", "visible_rows", "25");
        await prefs.SetAsync("heatmap", "visible_rows", "bad");
        await prefs.ResetTargetAsync("heatmap");

        Assert.Equal(["heatmap", "heatmap"], seen);
    }

    [Fact]
    public async Task A_card_without_any_applicable_layer_is_returned_as_is()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        var card = Heatmap("a", "6");

        Assert.Same(card, Viewed(prefs, card, "heatmap", "matrix"));
        await prefs.SetAsync("heatmap", "visible_rows", "25");
        await prefs.ResetTargetAsync("heatmap");
        Assert.Same(card, Viewed(prefs, card, "heatmap", "matrix"));
    }

    [Fact]
    public async Task All_lists_every_saved_layer()
    {
        var prefs = new ViewerPreferences(Declarations, new FakeWriter());
        await prefs.SetAsync("heatmap", "visible_rows", "5");
        await prefs.SetAsync("heatmap", "grid_lines", "true");
        await prefs.SetAsync("table", "visible_rows", "7");

        var all = prefs.All();

        Assert.Equal(2, all.Count);
        Assert.Equal(2, all.Single(l => l.Target == "heatmap").Values.Count);
    }
}
