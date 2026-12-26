using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Layout;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// Viewport-class variant planning (presentation/layout/assembled-slot-plane, slot-plane.viewport-class-variants) — property-based per quality/block-grammar/property-based-testing:
/// the planning is a pure normalization, so its invariants are stated as laws over
/// generated placements, with fixed-string contracts kept as regression examples.
/// </summary>
public class PlacementVariantsPlanningTests
{
    private static Gen<(int Columns, int Span, int Col, int Row)> Placements() =>
        from columns in Gen.Choose(1, 24)
        from span in Gen.Choose(1, columns)
        from col in Gen.Choose(0, columns)
        from row in Gen.Choose(0, 3)
        select (columns, span, col, row);

    [Property]
    public Property Class_variants_never_escape_their_class_grid()
    {
        return Prop.ForAll(Placements().ToArbitrary(), t =>
        {
            var (columns, span, col, row) = t;
            var variants = PlacementVariantsPlanning.For(new PlacementDefinition(row, col, span), columns);

            // NB: F# records from C# — `==` is reference equality, structural comparison is .Equals.
            return (variants.Wide.Equals(new PlacementDefinition(row, col, span)))
                .Label("wide is the declared placement")
                .And(variants.Mid.Span >= 1).Label("mid span at least one")
                .And(variants.Mid.Span <= PlacementVariantsPlanning.MidColumns(columns)).Label("mid span within mid grid")
                .And(variants.Mid.Row == 0 && variants.Mid.Col == 0).Label("mid auto-flows")
                .And(variants.Narrow.Equals(new PlacementDefinition(0, 0, 1))).Label("narrow stacks full width");
        });
    }

    [Property]
    public Property Full_width_placement_stays_full_width_in_every_class()
    {
        return Prop.ForAll(Gen.Choose(1, 24).ToArbitrary(), columns =>
        {
            var variants = PlacementVariantsPlanning.For(new PlacementDefinition(0, 0, columns), columns);

            return (variants.Mid.Span == PlacementVariantsPlanning.MidColumns(columns))
                .Label("mid span equals the mid grid")
                .And(variants.Narrow.Span == 1).Label("narrow span equals the narrow grid");
        });
    }

    [Property]
    public Property Span_scaling_is_monotonic_in_the_declared_span()
    {
        var spans = from columns in Gen.Choose(1, 24)
                    from left in Gen.Choose(1, columns)
                    from right in Gen.Choose(left, columns)
                    select (columns, left, right);

        return Prop.ForAll(spans.ToArbitrary(), t =>
        {
            var (columns, left, right) = t;
            var mid = PlacementVariantsPlanning.MidColumns(columns);

            return (PlacementVariantsPlanning.ScaleSpan(left, columns, mid)
                <= PlacementVariantsPlanning.ScaleSpan(right, columns, mid))
                .Label($"span {left} scales to no more than span {right}");
        });
    }

    [Property]
    public Property Slot_style_projects_all_three_classes_and_no_final_grid_properties()
    {
        return Prop.ForAll(Placements().ToArbitrary(), t =>
        {
            var (columns, span, col, row) = t;
            var properties = CssStyle.Parse(PlacementGridCss.SlotStyle(
                PlacementVariantsPlanning.For(new PlacementDefinition(row, col, span), columns)));
            var expected = new[] { "--gc", "--gr", "--gc-mid", "--gr-mid", "--gc-narrow", "--gr-narrow" };

            return expected.All(properties.ContainsKey).Label("all six slot variables present")
                .And(properties.Count == expected.Length).Label("only slot variables")
                .And(!properties.ContainsKey("grid-column") && !properties.ContainsKey("grid-row")).Label("no final grid properties");
        });
    }

    [Property]
    public Property Container_variables_carry_track_counts_per_class()
    {
        return Prop.ForAll(Gen.Choose(1, 24).ToArbitrary(), columns =>
        {
            var mid = PlacementVariantsPlanning.MidColumns(columns);
            var host = CssStyle.Parse(PlacementGridCss.HostGridVariables(new LayoutDefinition { Columns = columns }));
            var interior = CssStyle.Parse(PlacementGridCss.InteriorGridVariables(columns));

            return (host["--grid-columns"] == columns.ToString()).Label("host column count")
                .And(host["--tracks"] == $"repeat({columns}, minmax(0,1fr))").Label("wide tracks")
                .And(host["--tracks-mid"] == $"repeat({mid}, minmax(0,1fr))").Label("mid tracks")
                .And(host["--tracks-narrow"] == "repeat(1, minmax(0,1fr))").Label("narrow tracks")
                .And(interior["--card-tracks"] == $"repeat({columns}, minmax(0,1fr))").Label("interior wide tracks")
                .And(interior["--card-tracks-mid"] == $"repeat({mid}, minmax(0,1fr))").Label("interior mid tracks")
                .And(interior["--card-tracks-narrow"] == "repeat(1, minmax(0,1fr))").Label("interior narrow tracks");
        });
    }

    [Fact]
    public void Chrome_variants_keep_the_declared_cells_through_mid()
    {
        var variants = PlacementVariantsPlanning.ForFixedMid(new PlacementDefinition(1, 3, 1));

        Assert.Equal(variants.Wide, variants.Mid);
        Assert.Equal(new PlacementDefinition(0, 0, 1), variants.Narrow);
    }
}
