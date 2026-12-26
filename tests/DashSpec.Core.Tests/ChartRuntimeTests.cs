using DashSpec.Abstractions.Query;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Parsing;
using Xunit;

namespace DashSpec.Core.Tests;

public class ChartRuntimeTests
{
    [Fact]
    public void Parse_transform_series_block()
    {
        var doc = DashSpecTestRowTypes.ParseDashboard("""

            module dashboard t
                  import types from Fixtures.QueryRowTypes
              configuration
              diagramlibrary = "lib.toml"
              end configuration
              report
              title = "T"
              card c as "C"
              diagram line
              x = usage_date
              y = value
              series = app_name
              end line
              transform series
              other = "Прочее"
              max = 4
              end transform
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""");

        var card = doc.Cards[0];
        Assert.Equal("lib.toml", doc.DiagramLibraryPath);
        Assert.Null(card.Presentation);
        Assert.NotNull(card.SeriesTransform);
        Assert.Equal(4, card.SeriesTransform!.Value.Max);
        Assert.Equal("Прочее", card.SeriesTransform.Value.OtherLabel?.Value);
    }

    [Fact]
    public void Parse_rejects_presentation_block_on_card()
    {
        Assert.Throws<DashSpecParseException>(() => DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card c as "C"
              presentation
              legend = right
              end presentation
              diagram line
              x = usage_date
              y = value
              end line
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """));
    }

    [Fact]
    public void CardChromeResolver_merges_library_presets()
    {
        var library = SpecLibraryLoader.Parse(
        [
            "[presentation.line_bottom_300]",
            "legend = \"bottom\"",
            "height = \"300\"",
            "[transform.series.top5]",
            "max = 5",
            "other = \"Other\"",
        ]);

        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card c as "C"
              diagram line
              x = a
              y = value
              series = s
              end line
              transform series
              use = top5
              end transform
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""").Cards[0].WithPresentation(Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(
            new PresentationBlock
            {
                UsePreset = Microsoft.FSharp.Core.FSharpOption<string>.Some("line_bottom_300"),
                Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            }));

        var presentation = CardChromeResolver.ResolveChartPresentation(card, library);
        Assert.Equal("bottom", presentation.Legend);
        Assert.Equal(300, presentation.HeightPx);

        var transform = CardChromeResolver.ResolveSeriesTransform(card, library);
        Assert.NotNull(transform);
        Assert.Equal(5, transform!.Max);
        Assert.Equal("Other", transform.OtherLabel);
    }

    [Fact]
    public void ChartPresentation_reads_orientation_from_presentation()
    {
        var library = SpecLibraryLoader.Parse(
        [
            "[presentation.bar_horizontal_320]",
            "legend = \"bottom\"",
            "height = \"320\"",
            "orientation = \"horizontal\"",
        ]);

        var fromDiagram = ChartPresentation.FromProperties(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["orientation"] = "horizontal",
            });
        Assert.True(fromDiagram.IsHorizontal);

        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card c as "C"
              diagram bar
              x = a
              y = value
              end bar
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""").Cards[0].WithPresentation(Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(
            new PresentationBlock
            {
                UsePreset = Microsoft.FSharp.Core.FSharpOption<string>.Some("bar_horizontal_320"),
                Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            }));

        var presentation = CardChromeResolver.ResolveChartPresentation(card, library);
        Assert.True(presentation.IsHorizontal);

        var verticalPresentationBlock = new PresentationBlock
        {
            UsePreset = Microsoft.FSharp.Core.FSharpOption<string>.Some("bar_horizontal_320"),
            Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["orientation"] = "vertical",
            },
        };
        var verticalCard = card.WithPresentation(
            Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(verticalPresentationBlock));
        var verticalPresentation = CardChromeResolver.ResolveChartPresentation(verticalCard, library);
        Assert.False(verticalPresentation.IsHorizontal);
    }

    [Fact]
    public void DiagramBindings_bar_category_value_aliases()
    {
        var diagram = new DiagramDefinition("bar", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["category"] = "app_name",
            ["value"] = "distinct_users",
        }, null);

        Assert.Equal("app_name", DiagramBindings.Column(diagram, "x"));
        Assert.Equal("distinct_users", DiagramBindings.Column(diagram, "y"));
        Assert.Equal(["app_name", "distinct_users"], DiagramBindings.SelectedSqlColumns(diagram).OrderBy(x => x).ToList());
    }

    [Fact]
    public void ChartPresentation_reads_scale_value_from_presentation()
    {
        var presentation = ChartPresentation.FromProperties(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["scale_value"] = "integer",
            });
        Assert.Equal(ChartAxisScale.Integer, presentation.ValueAxisScale);

        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card c as "C"
              diagram bar
              category = app_name
              value = value
              end bar
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""").Cards[0].WithPresentation(Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(
            new PresentationBlock
            {
                Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["scale_value"] = "integer",
                },
            }));

        var resolved = CardChromeResolver.ResolveChartPresentation(card, null);
        Assert.Equal(ChartAxisScale.Integer, resolved.ValueAxisScale);
    }

    [Fact]
    public void BuildLineOrBar_builds_category_bar_with_category_value_bindings()
    {
        var diagram = new DiagramDefinition("bar", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["category"] = "app_name",
            ["value"] = "peak_concurrent_proxy",
            ["orientation"] = "horizontal",
        }, null);

        var rows = TypedRowBatchTestKit.FromDictionaries(
        [
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["app_name"] = "Tekla Structures",
                ["peak_concurrent_proxy"] = 12d,
            },
        ]);

        var card = CardTestData.Create(
            "c",
            "C",
            diagram,
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [],
            []);

        var payload = ChartDataBuilder.BuildLineOrBar(rows, diagram, null, card, null);

        Assert.Equal(["Tekla Structures"], payload.Labels);
        Assert.Equal(12d, payload.Series[0].Values[0]);
    }

    [Fact]
    public void BuildLineOrBar_builds_category_bar_with_reference_bindings()
    {
        var diagram = new DiagramDefinition("bar", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["category"] = "app_name",
            ["value"] = "peak_concurrent_proxy",
            ["reference"] = "purchased_seats",
            ["reference_as"] = "Куплено",
            ["orientation"] = "horizontal",
        }, null);

        var rows = TypedRowBatchTestKit.FromDictionaries(
        [
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["app_name"] = "Cursor IDE",
                ["peak_concurrent_proxy"] = 6d,
                ["purchased_seats"] = 5d,
            },
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["app_name"] = "Tekla Structures",
                ["peak_concurrent_proxy"] = 3d,
                ["purchased_seats"] = 50d,
            },
        ]);

        var card = CardTestData.Create(
            "c",
            "C",
            diagram,
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [],
            []);

        var payload = ChartDataBuilder.BuildLineOrBar(rows, diagram, null, card, null);

        Assert.Equal(["Cursor IDE", "Tekla Structures"], payload.Labels);
        Assert.Equal(6d, payload.Series[0].Values[0]);
        Assert.Equal(3d, payload.Series[0].Values[1]);
        Assert.NotNull(payload.ReferenceValues);
        Assert.Equal(5d, payload.ReferenceValues![0]);
        Assert.Equal(50d, payload.ReferenceValues[1]);
        Assert.Equal("Куплено", payload.ReferenceLabel);
        Assert.Equal("#60a5fa", payload.Series[0].PointColors![0]);
        Assert.Contains("purchased_seats", DiagramBindings.SelectedSqlColumns(diagram));
    }

    [Fact]
    public void ChartPresentation_ignores_legacy_diagram_scale_y()
    {
        var fromLegacyKey = ChartPresentation.FromProperties(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["scale_y"] = "integer",
            });
        Assert.Equal(ChartAxisScale.Decimal, fromLegacyKey.ValueAxisScale);

        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card c as "C"
              diagram bar
              x = app_name
              y = value
              scale_y = integer
              end bar
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""").Cards[0];

        var presentation = CardChromeResolver.ResolveChartPresentation(card, null);
        Assert.Equal(ChartAxisScale.Decimal, presentation.ValueAxisScale);
    }

    [Fact]
    public void ResolveChartPresentation_reads_category_value_axis_labels_from_bar_diagram()
    {
        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card peak as "Peak"
              diagram bar
              category = app_name as "Продукт"
              value = peak_concurrent_proxy as "Пик (proxy)"
              end bar
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""").Cards[0];

        var presentation = CardChromeResolver.ResolveChartPresentation(card, null);
        Assert.Equal("Продукт", presentation.CategoryAxisLabel);
        Assert.Equal("Пик (proxy)", presentation.ValueAxisLabel);
    }

    [Fact]
    public void ChartPresentation_percent_scale_defaults_axis_max_to_100()
    {
        var presentation = ChartPresentation.FromProperties(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["scale_value"] = "percent",
            });

        Assert.Equal(ChartAxisScale.Percent, presentation.ValueAxisScale);
        Assert.Equal(100, presentation.ValueAxisMax);
    }

    [Fact]
    public void ResolveChartPresentation_merges_nested_presentation_y_max_for_utilization_bar()
    {
        var library = SpecLibraryLoader.Parse(
        [
            "[presentation.bar_utilization_percent]",
            "scale_value = \"percent\"",
            "value_axis_max = \"100\"",
        ]);

        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card utilization_bar as "Utilization"
              diagram bar
              category = app_name
              value = utilization_pct
              end bar
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """).Cards[0].WithPresentation(Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(
            new PresentationBlock
            {
                UsePreset = Microsoft.FSharp.Core.FSharpOption<string>.Some("bar_utilization_percent"),
                Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            }));

        var resolved = CardDiagramResolver.Resolve(card, library);
        var presentation = CardChromeResolver.ResolveChartPresentation(resolved.Card, library);

        Assert.Equal(ChartAxisScale.Percent, presentation.ValueAxisScale);
        Assert.Equal(100, presentation.ValueAxisMax);
    }

    [Fact]
    public void CategoryChartPayloadBuilder_marks_bars_over_percent_cap_red()
    {
        var library = SpecLibraryLoader.Parse(
        [
            "[presentation.bar_utilization_percent]",
            "color_mode = \"single\"",
            "default = \"#60a5fa\"",
            "scale_value = \"percent\"",
            "y_max = \"100\"",
        ]);

        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card c as "C"
              diagram bar
              category = app_name
              value = utilization_pct
              end bar
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""").Cards[0].WithPresentation(Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(
            new PresentationBlock
            {
                UsePreset = Microsoft.FSharp.Core.FSharpOption<string>.Some("bar_utilization_percent"),
                Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            }));

        var resolved = CardDiagramResolver.Resolve(card, library).Card;
        var payload = ChartDataBuilder.BuildLineOrBar(
            TypedRowBatchTestKit.FromDictionaries(
            [
                new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["app_name"] = "AutoCAD",
                    ["utilization_pct"] = 104d,
                },
                new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["app_name"] = "Revit",
                    ["utilization_pct"] = 80d,
                },
            ]),
            resolved.Diagram,
            seriesTransform: null,
            resolved,
            library);

        Assert.Equal("#ef4444", payload.Series[0].PointColors![0]);
        Assert.Equal("#60a5fa", payload.Series[0].PointColors![1]);
    }

    [Fact]
    public void CategoryChartPayloadBuilder_uses_color_column_when_bound()
    {
        var card = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              configuration
              diagramlibrary = "lib.toml"
              end configuration
              report
              title = "T"
              card c as "C"
              diagram bar
              category = app_name
              value = utilization_pct
              color = chart_color
              end bar
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """).Cards[0];

        var resolved = CardDiagramResolver.Resolve(card, library: null).Card;
        var payload = ChartDataBuilder.BuildLineOrBar(
            TypedRowBatchTestKit.FromDictionaries(
            [
                new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["app_name"] = "Tekla",
                    ["utilization_pct"] = 120d,
                    ["chart_color"] = "#e11d48",
                },
                new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["app_name"] = "AVEVA",
                    ["utilization_pct"] = 80d,
                    ["chart_color"] = "#2563eb",
                },
            ]),
            resolved.Diagram,
            seriesTransform: null,
            resolved,
            library: null);

        Assert.Equal("#e11d48", payload.Series[0].PointColors![0]);
        Assert.Equal("#2563eb", payload.Series[0].PointColors![1]);
    }

    [Fact]
    public void TablePresentation_reads_width_density_and_column_filters_from_presentation()
    {
        var card = DashSpecTestRowTypes.ParseDashboard("""

            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              card c as "C"
              diagram table
              columns = a, b
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """).Cards[0].WithPresentation(Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.Some(
            new PresentationBlock
            {
                Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["width"] = "content",
                    ["density"] = "compact",
                    ["column_filters"] = "false",
                    ["height"] = "280",
                },
            }));

        var presentation = CardChromeResolver.ResolveTablePresentation(card, library: null);
        Assert.Equal(TableWidthMode.Content, presentation.Width);
        Assert.Equal(TableDensity.Compact, presentation.Density);
        Assert.False(presentation.ColumnFilters);
        Assert.Equal(280, presentation.MaxHeightPx);
    }
}
