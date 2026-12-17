using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>dash/presentation/viewer-local-overrides: viewer layer over the authored presentation.</summary>
public sealed class ViewerOverlayTests
{
    private static readonly IReadOnlyList<ViewerPropertyDeclaration> Declarations =
    [
        ViewerPropertyDeclaration.Integer("visible_rows", min: 1, max: 200),
        ViewerPropertyDeclaration.Choice("color_scale", "heat", "cool", "mono"),
        ViewerPropertyDeclaration.Flag("grid_lines"),
    ];

    private static IReadOnlyDictionary<string, string> Author(params (string key, string value)[] items) =>
        items.ToDictionary(i => i.key, i => i.value, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Viewer_value_replaces_the_authored_one()
    {
        var effective = ViewerOverlay.Apply(
            Author(("visible_rows", "10"), ("color_scale", "heat")),
            Author(("visible_rows", "25")),
            Declarations);

        Assert.Equal("25", effective["visible_rows"]);
        Assert.Equal("heat", effective["color_scale"]);
    }

    [Fact]
    public void Without_a_viewer_value_the_authored_one_stays()
    {
        var effective = ViewerOverlay.Apply(Author(("visible_rows", "10")), Author(), Declarations);

        Assert.Equal("10", effective["visible_rows"]);
    }

    [Fact]
    public void Viewer_value_the_author_did_not_set_is_added()
    {
        var effective = ViewerOverlay.Apply(Author(), Author(("grid_lines", "true")), Declarations);

        Assert.Equal("true", effective["grid_lines"]);
    }

    [Theory]
    [InlineData("visible_rows", "-3")]
    [InlineData("visible_rows", "0")]
    [InlineData("visible_rows", "201")]
    [InlineData("visible_rows", "many")]
    [InlineData("color_scale", "rainbow")]
    [InlineData("grid_lines", "maybe")]
    public void Value_the_provider_does_not_accept_is_dropped_and_the_author_wins(string key, string bad)
    {
        var effective = ViewerOverlay.Apply(
            Author(("visible_rows", "10"), ("color_scale", "heat"), ("grid_lines", "false")),
            Author((key, bad)),
            Declarations);

        Assert.Equal(
            Author(("visible_rows", "10"), ("color_scale", "heat"), ("grid_lines", "false")).OrderBy(p => p.Key),
            effective.OrderBy(p => p.Key));
    }

    [Fact]
    public void Property_nobody_declared_is_ignored()
    {
        var effective = ViewerOverlay.Apply(Author(("visible_rows", "10")), Author(("mystery", "1")), Declarations);

        Assert.False(effective.ContainsKey("mystery"));
    }

    [Fact]
    public void Applying_never_changes_the_authored_values()
    {
        var author = Author(("visible_rows", "10"));

        _ = ViewerOverlay.Apply(author, Author(("visible_rows", "25")), Declarations);

        Assert.Equal("10", author["visible_rows"]);
    }

    [Fact]
    public void Reset_is_removing_the_entry_and_returns_the_authored_value()
    {
        var author = Author(("visible_rows", "10"));
        var viewer = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["visible_rows"] = "25" };

        Assert.Equal("25", ViewerOverlay.Apply(author, viewer, Declarations)["visible_rows"]);
        viewer.Remove("visible_rows");

        Assert.Equal("10", ViewerOverlay.Apply(author, viewer, Declarations)["visible_rows"]);
    }

    [Fact]
    public void Property_names_match_case_insensitively()
    {
        var effective = ViewerOverlay.Apply(Author(("Visible_Rows", "10")), Author(("visible_rows", "25")), Declarations);

        Assert.Equal("25", effective["visible_rows"]);
        Assert.Single(effective);
    }

    [Fact]
    public void Policy_is_a_named_overlay_policy_with_overlay_wins_semantics()
    {
        Assert.Equal("viewer-presentation", ViewerOverlay.Policy.Name);
        Assert.Equal(AIGuiders.Platform.Combinations.CombinationSemantics.OverlayWins, ViewerOverlay.Policy.Semantics);
    }
}
