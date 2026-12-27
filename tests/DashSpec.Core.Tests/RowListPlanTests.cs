using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Layout;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>Row templates and the borderless-table list plan (presentation/layout/row-template).</summary>
public sealed class RowListPlanTests
{
    public RowListPlanTests() => DashSpecParser.EnsureModuleParsersRegistered();

    private static LayoutBoardDefinition Row(string moduleName, string cells)
    {
        var board = LayoutProjector.parseLayoutFile($"""
            module layout {moduleName}
            namespace Test.Rows
            scope row

            [ {cells} ]
            """);
        return board;
    }

    [Fact]
    public void Stdlib_rows_declare_legend_roles_and_twelve_tracks()
    {
        var chart = RowTemplateCatalog.Resolve(EmptyDocument(), "legend_row");
        var matrix = RowTemplateCatalog.Resolve(EmptyDocument(), "legend_scale");

        Assert.Equal(["sign", "description"], chart.Rows[0].Select(LayoutBoardCellParser.refToken));
        Assert.Equal(["min", "scale", "max"], matrix.Rows[0].Select(LayoutBoardCellParser.refToken));
        Assert.Equal(LayoutScope.Row, chart.ModuleScope!.Value);
        Assert.Equal(LayoutScope.Row, matrix.ModuleScope!.Value);
    }

    [Fact]
    public void Scope_row_module_is_registered_and_a_later_import_replaces_the_same_name()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dashspec-row-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "first.ds"), """
                module layout legend_row
                namespace Test.Rows.First
                scope row

                [ sign:2 description:10 ]
                """);
            File.WriteAllText(Path.Combine(dir, "second.ds"), """
                module layout legend_row
                namespace Test.Rows.Second
                scope row

                [ sign:3 description:9 ]
                """);
            var document = DashSpecTestRowTypes.ParseDashboard("""
                module dashboard row_imports
                namespace Test.Rows
                import layouts from Test.Rows.First
                import layouts from Test.Rows.Second
                report
                  title = "Rows"
                end report
                end dashboard
                """, dir);

            Assert.True(document.ResolvedRowLayouts.ContainsKey("legend_row"));
            Assert.Equal(
                ["sign:3", "description:9"],
                document.ResolvedRowLayouts["legend_row"].Rows[0].ToArray());
            Assert.Equal(
                ["sign:3", "description:9"],
                RowTemplateCatalog.Resolve(document, "legend_row").Rows[0].ToArray());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Slot_scope_is_accepted_by_the_layout_model_without_a_consumer()
    {
        var board = LayoutProjector.parseLayoutFile("""
            module layout future_slot
            namespace Test.Rows
            scope slot

            [ x:1 y:11 ]
            """);

        Assert.Equal(LayoutScope.Slot, board.ModuleScope!.Value);
    }

    [Fact]
    public void Every_item_takes_one_row_and_columns_align_across_rows()
    {
        var plan = RowListPlan.Plan(
            "legend_row",
            Row("legend_row", "sign:1 description:11"),
            3,
            ["sign", "description"],
            "legend");

        Assert.Equal(3, plan.Rows.Count);
        Assert.Equal([1, 2, 3], plan.Rows.Select(row => row.Row).ToArray());
        Assert.All(plan.Rows, row =>
        {
            Assert.Equal(["sign", "description"], row.Cells.Select(cell => cell.Role).ToArray());
            Assert.Equal(new PlacementDefinition(row.Row, 1, 1), row.Cells[0].Placement.Wide);
            Assert.Equal(new PlacementDefinition(row.Row, 2, 11), row.Cells[1].Placement.Wide);
            Assert.Equal(row.Cells[0].Placement.Wide, row.Cells[0].Placement.Mid);
            Assert.Equal(new PlacementDefinition(0, 0, 1), row.Cells[0].Placement.Narrow);
        });
    }

    [Theory]
    [InlineData("a:1 b:1 c:10", new[] { 1, 1, 10 })]
    [InlineData("a:3 b:1", new[] { 9, 3 })]
    [InlineData("a:2 scale:8 max:2", new[] { 2, 8, 2 })]
    [InlineData("a:7 b:5", new[] { 7, 5 })]
    public void Weights_are_relative_and_convert_to_twelve_tracks(string cells, int[] expected)
    {
        var template = RowListPlan.Template("t", Row("t", cells));

        Assert.Equal(expected, template.Cells.Select(cell => cell.Tracks).ToArray());
        Assert.Equal(12, template.Cells.Sum(cell => cell.Tracks));
        Assert.All(template.Cells, cell => Assert.True(cell.Tracks >= 1));
    }

    [Fact]
    public void An_unfilled_role_is_a_loud_error_naming_template_role_and_consumer()
    {
        var ex = Assert.Throws<DashSpecParseException>(() => RowListPlan.Plan(
            "legend_row",
            Row("legend_row", "sign:1 caption:11"),
            1,
            ["sign", "description"],
            "legend"));

        Assert.Contains("legend_row", ex.Message);
        Assert.Contains("caption", ex.Message);
        Assert.Contains("legend", ex.Message);
    }

    private static DashSpec.Modeling.Parse.Document.DashboardDocument EmptyDocument() =>
        DashSpecTestRowTypes.ParseDashboard("""
            module dashboard row_probe
            namespace Test.Rows
            report
              title = "Rows"
            end report
            end dashboard
            """);
}
