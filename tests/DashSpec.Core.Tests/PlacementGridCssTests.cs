using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Layout;
using Xunit;

namespace DashSpec.Core.Tests;

public class PlacementGridCssTests
{
    private static Dictionary<string, PlacementDefinition> ChromePlacements() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["activity_slot"] = new(1, 1, 2),
        [CardLocalFilterChromeCompactor.ApplySlotId] = new(1, 3, 1),
        ["app_name"] = new(1, 4, 1),
    };

    public static IEnumerable<object[]> Styles()
    {
        yield return
        [
            "chrome grid keeps the apply column max-content through mid and stacks narrow",
            PlacementGridCss.ChromeGridStyle(ChromePlacements(), 4),
            new Dictionary<string, string>
            {
                ["--card-grid-columns"] = "4",
                ["--tracks"] = "minmax(0,1fr) minmax(0,1fr) max-content minmax(0,1fr)",
                ["--tracks-mid"] = "minmax(0,1fr) minmax(0,1fr) max-content minmax(0,1fr)",
                ["--tracks-narrow"] = "minmax(0,1fr)",
            },
        ];
        yield return
        [
            "empty chrome grid falls back to interior tracks",
            PlacementGridCss.ChromeGridStyle(new Dictionary<string, PlacementDefinition>(), 0),
            new Dictionary<string, string>
            {
                ["--card-grid-columns"] = "1",
                ["--card-tracks"] = "repeat(1, minmax(0,1fr))",
                ["--card-tracks-mid"] = "repeat(1, minmax(0,1fr))",
                ["--card-tracks-narrow"] = "repeat(1, minmax(0,1fr))",
            },
        ];
        yield return
        [
            "declared slot cells render as declared and auto cells as auto",
            PlacementGridCss.SlotStyle(PlacementVariantsPlanning.For(new PlacementDefinition(2, 3, 4), 12)),
            new Dictionary<string, string>
            {
                ["--gc"] = "3 / span 4",
                ["--gr"] = "2",
                ["--gc-mid"] = "auto / span 2",
                ["--gr-mid"] = "auto",
                ["--gc-narrow"] = "auto / span 1",
                ["--gr-narrow"] = "auto",
            },
        ];
        yield return
        [
            "default slot cells render as auto with their span",
            PlacementGridCss.SlotStyle(PlacementVariantsPlanning.For(new PlacementDefinition(0, 0, 4), 12)),
            new Dictionary<string, string>
            {
                ["--gc"] = "auto / span 4",
                ["--gr"] = "auto",
                ["--gc-mid"] = "auto / span 2",
                ["--gr-mid"] = "auto",
                ["--gc-narrow"] = "auto / span 1",
                ["--gr-narrow"] = "auto",
            },
        ];
        yield return
        [
            "group outer frame is full width everywhere and auto-flows after wide",
            PlacementGridCss.GroupOuterStyle(3),
            new Dictionary<string, string>
            {
                ["--gc"] = "1 / -1",
                ["--gr"] = "3",
                ["--gc-mid"] = "1 / -1",
                ["--gr-mid"] = "auto",
                ["--gc-narrow"] = "1 / -1",
                ["--gr-narrow"] = "auto",
            },
        ];
        yield return
        [
            "group outer row zero renders as auto",
            PlacementGridCss.GroupOuterStyle(0),
            new Dictionary<string, string>
            {
                ["--gc"] = "1 / -1",
                ["--gr"] = "auto",
                ["--gc-mid"] = "1 / -1",
                ["--gr-mid"] = "auto",
                ["--gc-narrow"] = "1 / -1",
                ["--gr-narrow"] = "auto",
            },
        ];
        yield return
        [
            "form grid emits twelve fluid tracks for wide and mid and one for narrow",
            PlacementGridCss.FormGridStyle(),
            new Dictionary<string, string>
            {
                ["--grid-columns"] = "12",
                ["--tracks"] = "repeat(12, minmax(0,1fr))",
                ["--tracks-mid"] = "repeat(12, minmax(0,1fr))",
                ["--tracks-narrow"] = "repeat(1, minmax(0,1fr))",
            },
        ];
        yield return
        [
            "host grid variables carry track counts per class",
            PlacementGridCss.HostGridVariables(new LayoutDefinition { Columns = 12 }),
            new Dictionary<string, string>
            {
                ["--grid-columns"] = "12",
                ["--tracks"] = "repeat(12, minmax(0,1fr))",
                ["--tracks-mid"] = "repeat(6, minmax(0,1fr))",
                ["--tracks-narrow"] = "repeat(1, minmax(0,1fr))",
            },
        ];
        yield return
        [
            "interior grid variables carry card track counts per class",
            PlacementGridCss.InteriorGridVariables(12),
            new Dictionary<string, string>
            {
                ["--card-grid-columns"] = "12",
                ["--card-tracks"] = "repeat(12, minmax(0,1fr))",
                ["--card-tracks-mid"] = "repeat(6, minmax(0,1fr))",
                ["--card-tracks-narrow"] = "repeat(1, minmax(0,1fr))",
            },
        ];
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void Style_cases(string name, string style, IReadOnlyDictionary<string, string> expected)
    {
        Assert.True(expected.Count > 0, name);
        CssStyle.AssertEquals(expected, style);
    }
}
