using System.Text.RegularExpressions;
using DashSpec.Abstractions.Plugins;
using DashSpec.Composition.Plugins;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>
/// ADR-0086 surfaces-as-plugins: a vertical plugin may own a page (<c>@page</c>) of its own.
/// The route set is the core viewer surface plus every loaded plugin's assembly — one set, read
/// by both the server endpoint builder and the client-side <c>&lt;Router&gt;</c>.
///
/// These tests keep that promise honest. Without them the repository teaches the opposite lesson:
/// the only <c>@page</c> components an agent can find in <c>src/</c> live in the core, so the
/// cheapest way to add a page is to add it to the core — which is exactly how the documentation
/// portal attempt grew <c>src/DashSpec.Portal</c> and <c>src/DashSpec.Admin</c>.
/// </summary>
public sealed partial class SurfacePageOwnershipTests
{
    /// <summary>
    /// Core pages — the ones the platform itself ships. Every other page belongs to a plugin.
    /// This list may only shrink: adding an entry here is an architecture decision, not a default,
    /// and the diff makes that decision visible.
    /// </summary>
    private static readonly Dictionary<string, string[]> CorePages = new(StringComparer.Ordinal)
    {
        ["src/DashSpec.Surface.Blazor/Components/Pages/Home.razor"] = ["/"],
        ["src/DashSpec.Surface.Blazor/Components/Pages/Help.razor"] = ["/help"],
        ["src/DashSpec.Surface.Blazor/Components/Pages/Spec.razor"] = ["/dev/spec"],

        // DEBT: the admin console is a Host page, but the Host is a composition root and must
        // stay thin (ADR-0074). It belongs to a plugin like every other product surface.
        ["src/DashSpec.Host/Components/Pages/Admin.razor"] = ["/admin", "/admin/{SectionId}"],
    };

    [Fact]
    public void Every_routable_page_belongs_to_a_plugin_or_to_the_declared_core_list()
    {
        var repoRoot = RepositoryRootLocator.Find();
        var unowned = new List<string>();

        foreach (var (relativePath, routes) in FindRoutablePages(repoRoot))
        {
            var isPluginOwned = relativePath.StartsWith("plugins/", StringComparison.Ordinal);
            if (isPluginOwned)
            {
                continue;
            }

            if (!CorePages.TryGetValue(relativePath, out var expected))
            {
                unowned.Add($"{relativePath}: route(s) {string.Join(", ", routes)} — not a plugin, not in the core list");
                continue;
            }

            var missing = expected.Where(route => !routes.Contains(route)).ToArray();
            var extra = routes.Where(route => !expected.Contains(route)).ToArray();
            if (missing.Length > 0 || extra.Length > 0)
            {
                unowned.Add(
                    $"{relativePath}: declared [{string.Join(", ", expected)}] but file has [{string.Join(", ", routes)}]"
                    + (missing.Length > 0 ? $" — missing: {string.Join(", ", missing)}" : string.Empty)
                    + (extra.Length > 0 ? $" — unexpected: {string.Join(", ", extra)}" : string.Empty));
            }
        }

        Assert.True(
            unowned.Count == 0,
            "Routable pages must be owned by a plugin (plugins/**) or declared in CorePages:" + Environment.NewLine
            + string.Join(Environment.NewLine, unowned));
    }

    /// <summary>The core list may only shrink — a deleted core page must be removed from it.</summary>
    [Fact]
    public void Core_page_list_has_no_stale_entries()
    {
        var repoRoot = RepositoryRootLocator.Find();
        var routable = FindRoutablePages(repoRoot)
            .ToDictionary(x => x.RelativePath, x => x.Routes, StringComparer.Ordinal);

        var stale = CorePages.Keys
            .Where(path => !routable.ContainsKey(path))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            stale.Length == 0,
            "CorePages lists pages that no longer exist — remove them (the list must shrink):" + Environment.NewLine
            + string.Join(Environment.NewLine, stale));
    }

    /// <summary>
    /// The teaching example must stay alive: at least one plugin owns a page. Without it the
    /// repository again demonstrates only "pages live in the core".
    /// </summary>
    [Fact]
    public void At_least_one_plugin_owns_a_page()
    {
        var repoRoot = RepositoryRootLocator.Find();
        var pluginPages = FindRoutablePages(repoRoot)
            .Where(x => x.RelativePath.StartsWith("plugins/", StringComparison.Ordinal))
            .ToArray();

        Assert.True(
            pluginPages.Length > 0,
            "No plugin owns a routable page — the vertical-plugin path has no working example left.");
    }

    /// <summary>
    /// The client-side router must read the kernel's assembly set. A literal list here is how
    /// plugin pages become invisible to the client router while still working server-side.
    /// </summary>
    [Fact]
    public void Client_router_reads_the_kernel_assembly_set_instead_of_a_literal()
    {
        var repoRoot = RepositoryRootLocator.Find();
        var routesPath = Path.Combine(repoRoot, "src", "DashSpec.Host", "Components", "Routes.razor");
        Assert.True(File.Exists(routesPath), $"not found: {routesPath}");

        var text = File.ReadAllText(routesPath);

        Assert.Contains("ComponentAssemblies", text, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "AdditionalAssemblies=\"new[]",
            text,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// The host must not hand-enumerate the kernel's component collections. That list is the thing
    /// that silently drifts: a new registration kind is added to the kernel and the host keeps
    /// serving the old set.
    /// </summary>
    [Fact]
    public void Host_does_not_hand_enumerate_kernel_component_collections()
    {
        var repoRoot = RepositoryRootLocator.Find();
        var hostExtension = Path.Combine(
            repoRoot,
            "src",
            "DashSpec.Host",
            "Configuration",
            "DashSpecHostWebApplicationExtensions.cs");
        Assert.True(File.Exists(hostExtension), $"not found: {hostExtension}");

        var text = File.ReadAllText(hostExtension);

        Assert.Contains("ComponentAssemblies", text, StringComparison.Ordinal);

        foreach (var collection in new[]
                 {
                     "VizComponents",
                     "FilterWidgetComponents",
                     "CardChromeComponents",
                     "PluginComponents",
                     "HeadComponents",
                     "ScriptsComponents",
                 })
        {
            Assert.DoesNotContain($"contributorRegistry.{collection}", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The mechanism itself: a loaded plugin's assembly is routable. A plugin that owns a page and
    /// registers no component at all must still reach the router — otherwise "own a page" and
    /// "contribute a component" become two different, undocumented contracts.
    /// </summary>
    [Fact]
    public void A_loaded_plugins_assembly_is_routable_even_without_component_contributions()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new PageOnlyPlugin());

        Assert.Contains(
            typeof(PageOnlyPlugin).Assembly,
            registry.ComponentAssemblies);
    }

    private sealed class PageOnlyPlugin : IDashSpecPlugin
    {
        public string Id => "test_page_only";

        public string DisplayName => "Test plugin owning a page only";

        public PluginTier Tier => PluginTier.Extended;

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void RegisterContributors(IDashSpecContributorRegistry registry)
        {
            // Deliberately empty: owning a page must not require contributing a component.
        }
    }

    private static IEnumerable<(string RelativePath, string[] Routes)> FindRoutablePages(string repoRoot)
    {
        foreach (var root in new[] { "src", "plugins" })
        {
            var rootPath = Path.Combine(repoRoot, root);
            if (!Directory.Exists(rootPath))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(rootPath, "*.razor", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                {
                    continue;
                }

                var routes = PageDirective().Matches(File.ReadAllText(file))
                    .Select(m => m.Groups[1].Value)
                    .ToArray();

                if (routes.Length == 0)
                {
                    continue;
                }

                var relative = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
                yield return (relative, routes);
            }
        }
    }

    [GeneratedRegex(@"@page\s+""([^""]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex PageDirective();
}
