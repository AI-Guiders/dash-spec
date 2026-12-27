using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viz;
using DashSpec.Composition.Plugins;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>presentation/render-stack/renderer-resolution: each renderer declares the families it draws; one family, one renderer.</summary>
public sealed class RendererResolutionTests
{
    private sealed class Plugin(string id, params string[] families) : IVizPlugin
    {
        public string Id => id;

        public IReadOnlyList<string> Families => families;
    }

    [Fact]
    public void A_family_goes_to_the_renderer_that_declares_it()
    {
        var registry = new VizPluginRegistry([new Plugin("radzen", "chart", "table"), new Plugin("input-form", "form")]);

        Assert.Equal("radzen", registry.Resolve("table"));
        Assert.Equal("input-form", registry.Resolve("FORM"));
    }

    [Fact]
    public void A_family_nobody_declares_is_an_error_listing_what_is_declared()
    {
        var registry = new VizPluginRegistry([new Plugin("radzen", "chart", "table")]);

        var error = Assert.Throws<InvalidOperationException>(() => registry.Resolve("sankey"));

        Assert.Contains("sankey", error.Message);
        Assert.Contains("chart", error.Message);
    }

    [Fact]
    public void A_family_declared_twice_fails_at_start()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            new VizPluginRegistry([new Plugin("a", "matrix"), new Plugin("b", "matrix")]));

        Assert.Contains("matrix", error.Message);
        Assert.Contains("'a'", error.Message);
        Assert.Contains("'b'", error.Message);
    }

    private sealed class FakeStack(string name) : IRenderStack
    {
        public string Name => name;

        public IRenderStackControlsSpecification Controls => null!;
    }

    [Fact]
    public void The_host_stack_is_found_by_name()
    {
        var stack = RenderStackChoice.Pick([new FakeStack("radzen")], "RADZEN");

        Assert.Equal("radzen", stack.Name);
    }

    [Fact]
    public void An_unknown_host_stack_is_an_error_listing_the_registered_ones()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            RenderStackChoice.Pick([new FakeStack("radzen")], "radzn"));

        Assert.Contains("radzn", error.Message);
        Assert.Contains("radzen", error.Message);
    }

    [Fact]
    public void A_card_slot_has_a_diagram_host_and_every_stack_family_has_a_renderer()
    {
        var plugins = new List<IDashSpecPlugin>();
        var registry = new DashSpec.Composition.Plugins.DashSpecContributorRegistry();
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        _ = typeof(DashSpec.Stack.Radzen.RadzenRenderStack).Assembly;
        _ = typeof(DashSpec.Plugin.Viz.RadzenUI.Plugins.RadzenVizDashSpecPlugin).Assembly;
        DashSpec.Surface.Blazor.Composition.SurfaceCompositionServices.RegisterBuiltInPlugins(
            registry, services, new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(), plugins.Add);

        Assert.True(
            registry.PluginComponents.ContainsKey(DashSpecPluginComponents.CardDiagram),
            "no plugin registers the card diagram host: slots render empty");

        var renderers = services
            .Where(d => d.ServiceType == typeof(IVizPlugin))
            .Select(d => d.ImplementationInstance as IVizPlugin)
            .OfType<IVizPlugin>()
            .ToList();
        var registryOfRenderers = new VizPluginRegistry(renderers);
        foreach (var family in new[] { "chart", "table", "scalar", "matrix", "gantt" })
        {
            Assert.False(string.IsNullOrEmpty(registryOfRenderers.Resolve(family)), family);
        }
    }

    [Fact]
    public void The_stack_does_not_route_renderers()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src/DashSpec.Abstractions/Viz/IRenderStack.cs"));

        Assert.DoesNotContain("FamilyPlugins", source, StringComparison.Ordinal);
        Assert.DoesNotContain("KindPlugins", source, StringComparison.Ordinal);
    }

    [Fact]
    public void The_stack_is_a_core_plugin_that_registers_its_render_stack()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        var plugin = new DashSpec.Stack.Radzen.RadzenStackPlugin();
        plugin.ConfigureServices(services, new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());

        Assert.Equal("radzen", plugin.Id);
        Assert.Equal(PluginTier.Core, plugin.Tier);
        var stack = Assert.Single(services, d => d.ServiceType == typeof(IRenderStack));
        Assert.Equal(typeof(DashSpec.Stack.Radzen.RadzenRenderStack), stack.ImplementationType);
        Assert.Equal(plugin.Id, new DashSpec.Stack.Radzen.RadzenRenderStack().Name);
    }

    [Fact]
    public void The_host_builder_picks_the_stack_only_after_plugin_registration()
    {
        var repo = RepoRoot();
        var source = File.ReadAllText(Path.Combine(repo, "src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs"));
        var loader = File.ReadAllText(Path.Combine(repo, "src/DashSpec.Host/Plugins/DashSpecPluginLoader.cs"));
        var pluginsAt = source.IndexOf("DashSpecPluginLoader.RegisterPlugins", StringComparison.Ordinal);
        var pickAt = source.IndexOf("RenderStackChoice.Pick", StringComparison.Ordinal);

        Assert.True(pluginsAt >= 0, "plugin registration not found in the host builder");
        Assert.True(pickAt > pluginsAt, "the stack is picked before plugins are registered");
        Assert.DoesNotContain("AddRadzenRenderStack", source, StringComparison.Ordinal);
        var stackPluginAt = loader.IndexOf("new RadzenStackPlugin()", StringComparison.Ordinal);
        var rendererAssemblyAt = loader.IndexOf("RadzenVizDashSpecPlugin).Assembly", StringComparison.Ordinal);
        var surfaceScanAt = loader.IndexOf("SurfaceCompositionServices.RegisterBuiltInPlugins", StringComparison.Ordinal);
        Assert.True(stackPluginAt >= 0, "the stack plugin is not registered by the host plugin loader");
        Assert.True(
            rendererAssemblyAt >= 0 && rendererAssemblyAt < surfaceScanAt,
            "the renderer assembly must be loaded before the surface plugin discovery");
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