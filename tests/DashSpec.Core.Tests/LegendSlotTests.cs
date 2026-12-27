using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Layout;
using Microsoft.FSharp.Core;
using Xunit;
using DashSpecParseException = DashSpec.Execution.Runtime.DashSpecParseException;

namespace DashSpec.Core.Tests;

/// <summary>Legend as a card interior slot and its row-template list (presentation/card-interior/legend-slot).</summary>
public sealed class LegendSlotTests
{
    public LegendSlotTests() => DashSpecParser.EnsureModuleParsersRegistered();

    private static DashboardDocument ChartDocument(string? layout = null)
    {
        var layoutText = layout is null
            ? string.Empty
            : $"""
              layout
                {layout}
              end layout
              """;
        return DashSpecTestRowTypes.ParseDashboard($$"""
            module dashboard legend_probe
            namespace Demo.Legend
            import types from Fixtures.QueryRowTypes
            report
              title = "Legend"
              card c as "C"
                {{layoutText}}
                diagram line
                  x = a
                  y = value
                end line
                data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
            end report
            end dashboard
            """);
    }

    private static DashboardDocument WithLegendWord(DashboardDocument document, string? word)
    {
        var card = document.Cards[0];
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (word is not null)
        {
            props["legend"] = word;
        }

        var block = new PresentationBlock(FSharpOption<string>.None, props);
        var updated = card.WithPresentation(FSharpOption<PresentationBlock>.Some(block));
        return document.WithCards([updated]);
    }

    private static IReadOnlyList<Slot> Interior(DashboardDocument document) =>
        SlotPlaneBuilder.Build(document).CardInteriors[document.Cards[0].Id];

    private static Slot LegendSlot(IReadOnlyList<Slot> interior) =>
        interior.Single(slot => WiringNodeIdModule.value(slot.Node.Id) == CardInteriorSlots.Legend);

    [Fact]
    public void A_chart_card_gets_an_interior_legend_chrome_slot_and_hidden_removes_it()
    {
        var visible = Interior(ChartDocument());
        var legend = LegendSlot(visible);
        Assert.Equal(WiringNodeKind.Chrome, legend.Node.Kind);
        Assert.Equal(LayoutSlotScope.CardInterior, legend.Scope);
        Assert.Equal(PlacementProvenance.RecordedDefault, legend.Provenance);

        var hidden = Interior(WithLegendWord(ChartDocument(), "hidden"));
        Assert.DoesNotContain(hidden, slot => WiringNodeIdModule.value(slot.Node.Id) == CardInteriorSlots.Legend);
    }

    [Theory]
    [InlineData(null, 2, 1, 12)]
    [InlineData("bottom", 2, 1, 12)]
    [InlineData("top", 1, 1, 12)]
    [InlineData("left", 1, 1, 3)]
    [InlineData("right", 1, 10, 3)]
    public void Side_words_place_the_legend_slot_in_the_interior(
        string? word,
        int row,
        int column,
        int span)
    {
        var document = word is null ? ChartDocument() : WithLegendWord(ChartDocument(), word);
        var legend = LegendSlot(Interior(document));

        Assert.Equal(new PlacementDefinition(row, column, span), legend.Placement.Wide);
    }

    [Fact]
    public void Left_and_right_share_the_first_diagram_row_by_weights_with_a_three_track_column()
    {
        var board = LayoutBoardDefinition.FromCardRows([["heatmap:3", "drill:1"]]);

        var right = LegendSlotLayout.Apply(board, SlotSide.Right, "heatmap", 12);
        var left = LegendSlotLayout.Apply(board, SlotSide.Left, "heatmap", 12);

        Assert.Equal(["heatmap:6", "drill:3", "legend:3"], right.Rows[0].ToArray());
        Assert.Equal(["legend:3", "heatmap:6", "drill:3"], left.Rows[0].ToArray());
    }

    [Fact]
    public void Author_token_wins_and_a_token_with_hidden_legend_is_a_loud_error_with_the_card_name()
    {
        var authored = Interior(ChartDocument("[ diagram:6 legend:6 ]"));
        var legend = LegendSlot(authored);
        Assert.Equal(new PlacementDefinition(1, 7, 6), legend.Placement.Wide);
        Assert.Equal(PlacementProvenance.Declared, legend.Provenance);

        var hidden = WithLegendWord(ChartDocument("[ diagram legend ]"), "hidden");
        var ex = Assert.Throws<DashSpecParseException>(() => SlotPlaneBuilder.Build(hidden));
        Assert.Contains("c", ex.Message);
        Assert.Contains("hidden", ex.Message);
    }

    [Fact]
    public void Removing_the_author_token_lets_the_viewer_hide_an_authored_legend_without_an_error()
    {
        var card = ChartDocument("[ diagram:6 legend:6 ]").Cards[0];
        var stripped = card.WithInteriorBoard(FSharpOption<LayoutBoardDefinition>.Some(
            LegendSlotLayout.RemoveToken(card.InteriorBoard!.Value)));
        var hiddenCard = stripped.WithPresentation(FSharpOption<PresentationBlock>.Some(
            new PresentationBlock(FSharpOption<string>.None,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["legend"] = "hidden" })));
        var spec = LegendSlotSpec.Resolve(hiddenCard, null, "line");

        var placements = CardInteriorLayoutCompactor.Compact(hiddenCard, [], 12, spec);

        Assert.Equal(LegendSlotState.Hidden, spec.State);
        Assert.False(placements.ContainsKey(CardInteriorSlots.Legend));
        Assert.True(placements.ContainsKey(CardInteriorSlots.Diagram));
    }

    [Fact]
    public async Task Viewer_layer_legend_side_changes_the_legend_slot()
    {
        var document = ChartDocument();
        var card = document.Cards[0];
        var prefs = new ViewerPreferences(
            [ViewerPropertyDeclaration.Choice("legend", "hidden", "top", "bottom", "left", "right").WithAppliesTo("chart")],
            new NullCookieWriter());
        await prefs.SetAsync("chart", "legend", "left");
        var effective = prefs.Resolve(card, null, "line", "chart");
        var updated = card.WithPresentation(FSharpOption<PresentationBlock>.Some(
            new PresentationBlock(FSharpOption<string>.None, effective.Properties)));

        var legend = LegendSlot(Interior(document.WithCards([updated])));

        Assert.Equal(new PlacementDefinition(1, 1, 3), legend.Placement.Wide);
    }

    [Fact]
    public void Legend_row_is_a_borderless_table_of_the_series_and_the_heatmap_is_one_scale_row()
    {
        var document = ChartDocument();
        var chartCard = document.Cards[0].WithPresentation(FSharpOption<PresentationBlock>.Some(
            new PresentationBlock(FSharpOption<string>.None,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["legend"] = "bottom" })));
        var chart = new ChartPayload(
            ["x1", "x2"],
            [
                new ChartSeries("first", [1, 2], Color: "#111111"),
                new ChartSeries("second", [2, 3], Color: "#222222"),
            ]);
        var chartPayload = new ChartCardPayload(chart, null, ChartPresentation.FromProperties(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["legend"] = "bottom" }));

        var chartLegend = CardLegendRenderBuilder.Build(document, chartCard, "line", chartPayload, null);

        Assert.NotNull(chartLegend);
        Assert.Equal("legend_row", chartLegend!.TemplateName);
        Assert.Equal(["first", "second"], chartLegend.Items.Select(item => item.Description ?? string.Empty).ToArray());
        Assert.Equal(["#111111", "#222222"], chartLegend.Items.Select(item => item.Color ?? string.Empty).ToArray());
        Assert.All(chartLegend.Items, item => Assert.Equal(LegendSignKind.Line, item.Sign));
        Assert.Equal(2, chartLegend.Plan.Rows.Count);
        Assert.Equal(new PlacementDefinition(1, 1, 1), chartLegend.Plan.Rows[0].Cells[0].Placement.Wide);
        Assert.Equal(new PlacementDefinition(1, 2, 11), chartLegend.Plan.Rows[0].Cells[1].Placement.Wide);
        Assert.Equal(new PlacementDefinition(2, 2, 11), chartLegend.Plan.Rows[1].Cells[1].Placement.Wide);

        var matrixCard = CardTestData.Create(
            "h",
            "H",
            new DiagramDefinition("heatmap", new Dictionary<string, string>(), null),
            DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            BoundFilters: [],
            LocalFilters: [],
            Legend: new LegendDefinition
            {
                MinLabel = FSharpOption<string>.Some("от {min}"),
                MaxLabel = FSharpOption<string>.Some("до {max}"),
            });
        var matrixPayload = new MatrixCardPayload(
            new MatrixPayload(["x"], ["y"], [[1.0]], 1, 5),
            null,
            MatrixPresentation.FromCard(matrixCard));
        var matrixLegend = CardLegendRenderBuilder.Build(document, matrixCard, "heatmap", matrixPayload, null);

        Assert.NotNull(matrixLegend);
        Assert.Equal("legend_scale", matrixLegend!.TemplateName);
        Assert.Single(matrixLegend.Plan.Rows);
        Assert.Equal(["min", "scale", "max"], matrixLegend.Plan.Rows[0].Cells.Select(cell => cell.Role).ToArray());
        Assert.Equal(new PlacementDefinition(1, 1, 2), matrixLegend.Plan.Rows[0].Cells[0].Placement.Wide);
        Assert.Equal(new PlacementDefinition(1, 3, 8), matrixLegend.Plan.Rows[0].Cells[1].Placement.Wide);
        Assert.Equal(new PlacementDefinition(1, 11, 2), matrixLegend.Plan.Rows[0].Cells[2].Placement.Wide);
        Assert.Equal("от 1", matrixLegend.Items[0].Min);
        Assert.Equal("до 5", matrixLegend.Items[0].Max);
    }

    [Fact]
    public void Radial_legend_items_are_categories_with_point_colors()
    {
        var document = ChartDocument();
        var card = document.Cards[0];
        var chart = new ChartPayload(
            ["Chrome", "Edge"],
            [new ChartSeries("default", [10, 5], PointColors: ["#aaaaaa", "#bbbbbb"])]);
        var payload = new ChartCardPayload(chart, null, ChartPresentation.FromProperties(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["legend"] = "right" }));

        var legend = CardLegendRenderBuilder.Build(document, card, "pie", payload, null);

        Assert.NotNull(legend);
        Assert.Equal(["Chrome", "Edge"], legend!.Items.Select(item => item.Description ?? string.Empty).ToArray());
        Assert.Equal(["#aaaaaa", "#bbbbbb"], legend.Items.Select(item => item.Color ?? string.Empty).ToArray());
        Assert.All(legend.Items, item => Assert.Equal(LegendSignKind.Circle, item.Sign));
    }

    [Fact]
    public void Report_row_module_replaces_the_stdlib_legend_row()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dashspec-legend-row-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "row.ds"), """
                module layout legend_row
                namespace MyReport.Layouts
                scope row

                [ sign:2 description:10 ]
                """);
            var document = DashSpecTestRowTypes.ParseDashboard("""
                module dashboard row_override_probe
                namespace Demo.Legend
                import layouts from MyReport.Layouts
                report
                  title = "Legend"
                end report
                end dashboard
                """, dir);
            var card = CardTestData.Create(
                "c",
                "C",
                new DiagramDefinition("line", new Dictionary<string, string>(), null),
                DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
                BoundFilters: [],
                LocalFilters: []);
            var chart = new ChartPayload(
                ["x"],
                [
                    new ChartSeries("first", [1], Color: "#111111"),
                    new ChartSeries("second", [2], Color: "#222222"),
                ]);
            var payload = new ChartCardPayload(chart, null, ChartPresentation.FromProperties(
                new Dictionary<string, string>()));

            var legend = CardLegendRenderBuilder.Build(document, card, "line", payload, null);

            Assert.NotNull(legend);
            Assert.Equal(new PlacementDefinition(1, 1, 2), legend!.Plan.Rows[0].Cells[0].Placement.Wide);
            Assert.Equal(new PlacementDefinition(1, 3, 10), legend.Plan.Rows[0].Cells[1].Placement.Wide);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Legend_renderer_only_fills_roles_through_placement_slots()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var razor = File.ReadAllText(Path.Combine(
            repoRoot, "src", "DashSpec.Surface.Blazor", "Components", "Dashboard", "CardLegendSlot.razor"));

        Assert.Contains("PlacementSlotGrid", razor);
        Assert.Contains("PlacementSlot", razor);
        Assert.DoesNotContain("grid-template-columns", razor);
        Assert.DoesNotContain("width:", razor, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class NullCookieWriter : IViewerCookieWriter
    {
        public Task WriteAsync(string name, string? value) => Task.CompletedTask;
    }
}
