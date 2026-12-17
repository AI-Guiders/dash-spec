using DashSpec.Abstractions.Viz;
using DashSpec.Composition.Plugins;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>dash/presentation/renderer-resolution: the renderer declares its families, the stack names the owner and delegates to guests.</summary>
public sealed class RendererResolutionTests
{
    private sealed class Plugin(
        string id,
        string[] families,
        IReadOnlyDictionary<string, string>? kinds = null,
        IReadOnlyDictionary<string, string>? familyGuests = null) : IVizPlugin
    {
        private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();

        public string Id => id;

        public IReadOnlyList<string> Families => families;

        public IReadOnlyDictionary<string, string> KindDelegations => kinds ?? None;

        public IReadOnlyDictionary<string, string> FamilyDelegations => familyGuests ?? None;
    }

    private sealed class Stack(string name) : IRenderStack
    {
        public string Name => name;

        public IRenderStackControlsSpecification Controls => null!;
    }

    private static Plugin Host(
        string[] families,
        IReadOnlyDictionary<string, string>? kinds = null,
        IReadOnlyDictionary<string, string>? familyGuests = null) =>
        new("radzen", families, kinds, familyGuests);

    private static Plugin Guest(string id, params string[] families) => new(id, families);

    private static VizPluginRegistry Registry(params IVizPlugin[] plugins) =>
        new(plugins, [new Stack("radzen")], new RenderStackSettings { HostStack = "radzen" });

    private static Dictionary<string, string> Map(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Host_renders_the_families_it_declares()
    {
        var registry = Registry(Host(["chart", "table", "gantt", "scalar"]));

        Assert.Equal("radzen", registry.Resolve("table", "table"));
        Assert.Equal("radzen", registry.Resolve("gantt", "gantt"));
    }

    [Fact]
    public void Kind_delegation_beats_family_delegation_and_the_host()
    {
        var registry = Registry(
            Host(["chart", "matrix"], kinds: Map(("heatmap", "echarts")), familyGuests: Map(("matrix", "matrix-canvas"))),
            Guest("matrix-canvas", "matrix"),
            Guest("echarts", "matrix"));

        Assert.Equal("echarts", registry.Resolve("matrix", "heatmap"));
    }

    [Fact]
    public void Family_delegation_beats_the_host_and_other_declarers()
    {
        var registry = Registry(
            Host(["chart", "matrix"], familyGuests: Map(("matrix", "matrix-canvas"))),
            Guest("matrix-canvas", "matrix"),
            Guest("echarts", "matrix"));

        Assert.Equal("matrix-canvas", registry.Resolve("matrix", "pivot"));
    }

    [Fact]
    public void A_family_the_host_does_not_know_goes_to_the_only_plugin_that_declares_it()
    {
        var registry = Registry(Host(["chart"]), Guest("input-form", "form"));

        Assert.Equal("input-form", registry.Resolve("form", "input"));
    }

    [Fact]
    public void A_family_nobody_declares_is_an_error_listing_what_is_declared()
    {
        var registry = Registry(Host(["chart", "table"]));

        var error = Assert.Throws<InvalidOperationException>(() => registry.Resolve("sankey", "sankey"));

        Assert.Contains("sankey", error.Message);
        Assert.Contains("chart", error.Message);
        Assert.Contains("table", error.Message);
    }

    [Fact]
    public void A_family_declared_by_two_plugins_without_delegation_fails_at_start()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Registry(
            Host(["chart"]),
            Guest("form-a", "form"),
            Guest("form-b", "form")));

        Assert.Contains("form", error.Message);
        Assert.Contains("form-a", error.Message);
        Assert.Contains("form-b", error.Message);
    }

    [Fact]
    public void A_family_with_several_declarers_is_fine_when_the_host_delegates_it()
    {
        var registry = Registry(
            Host(["chart"], familyGuests: Map(("matrix", "matrix-canvas"))),
            Guest("matrix-canvas", "matrix"),
            Guest("echarts", "matrix"));

        Assert.Equal("matrix-canvas", registry.Resolve("matrix", null));
    }

    [Fact]
    public void A_family_with_several_declarers_is_fine_when_the_host_declares_it()
    {
        var registry = Registry(Host(["matrix"]), Guest("echarts", "matrix"));

        Assert.Equal("radzen", registry.Resolve("matrix", null));
    }

    [Fact]
    public void A_missing_host_renderer_fails_at_start_and_lists_the_bundle()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Registry(Guest("echarts", "matrix")));

        Assert.Contains("radzen", error.Message);
        Assert.Contains("echarts", error.Message);
    }

    [Fact]
    public void A_delegation_to_a_guest_missing_from_the_bundle_fails_at_start()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Registry(
            Host(["chart"], kinds: Map(("heatmap", "echarts")))));

        Assert.Contains("echarts", error.Message);
        Assert.Contains("heatmap", error.Message);
    }

    [Fact]
    public void An_unknown_host_stack_fails_at_start()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new VizPluginRegistry(
            [Host(["chart"])],
            [new Stack("radzen")],
            new RenderStackSettings { HostStack = "selfmade" }));

        Assert.Contains("selfmade", error.Message);
        Assert.Contains("radzen", error.Message);
    }

    [Fact]
    public void The_registry_has_no_closed_table_of_default_renderers_and_no_silent_fallback()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src/DashSpec.Composition/Plugins/VizPluginRegistry.cs"));

        Assert.DoesNotContain("BuiltInDefaults", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SilentFallback", source, StringComparison.Ordinal);
        Assert.DoesNotContain("DS0582", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_stack_does_not_route_renderers()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src/DashSpec.Abstractions/Viz/IRenderStack.cs"));

        Assert.DoesNotContain("FamilyPlugins", source, StringComparison.Ordinal);
        Assert.DoesNotContain("KindPlugins", source, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DashSpec.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("DashSpec.slnx not found above the test output.");
    }
}