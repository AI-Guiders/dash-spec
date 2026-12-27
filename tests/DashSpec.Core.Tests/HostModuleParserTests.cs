using DashSpec.Execution.Parsing;
using DashSpecParser = DashSpec.Execution.Parsing.DashSpecParser;
using Xunit;

using DashSpec.Execution.Runtime;

namespace DashSpec.Core.Tests;

public sealed class HostModuleParserTests
{
    static HostModuleParserTests()
    {
        DashSpecParser.EnsureModuleParsersRegistered();
    }

    [Fact]
    public void Parse_host_with_catalog_presentation_and_links()
    {
        const string text = """
            module host demo

            catalog "catalogs/demo.dashcatalog"

            configuration
              language = "ru-RU"
              display_timezone = "Europe/Moscow"
            end configuration

            presentation
              product_title = "Demo"
              catalog_label = "Отчёт"
            end presentation

            links
              link portal as "Портал"
                url = "https://example/demo"
                topbar = true
              end link
            end links

            surfaces
              show help, settings
            end surfaces

            end host
            """;

        var host = DashSpecParser.ParseHost(text, @"D:\planet\dashspec");

        Assert.Equal("demo", host.Id);
        Assert.Equal("catalogs/demo.dashcatalog", host.CatalogPath);
        Assert.Equal("ru-RU", host.Configuration["language"]);
        Assert.Equal("Demo", host.Presentation["product_title"]);
        Assert.Equal("Отчёт", host.Presentation["catalog_label"]);
        Assert.Single(host.Links);
        Assert.Equal("Портал", host.Links[0].Label);
        Assert.Contains("help", host.Surfaces);
        Assert.Contains("settings", host.Surfaces);
    }

    [Fact]
    public void Parse_host_with_tabular_links()
    {
        const string text = """
            module host demo
            catalog "catalogs/demo.dashcatalog"

            links
              | id     | label  | url                  | topbar | settings |
              | portal | Портал | https://example/demo | true   | false    |
              | docs   | Доки   | https://example/docs | false  | true     |
            end links

            end host
            """;

        var host = DashSpecParser.ParseHost(text, @"D:\planet\dashspec");

        Assert.Equal(2, host.Links.Count);
        Assert.Equal("portal", host.Links[0].Id);
        Assert.Equal("Портал", host.Links[0].Label);
        Assert.Equal("https://example/demo", host.Links[0].Url);
        Assert.True(host.Links[0].Topbar);
        Assert.False(host.Links[0].Settings);
        Assert.Equal("docs", host.Links[1].Id);
        Assert.False(host.Links[1].Topbar);
        Assert.True(host.Links[1].Settings);
    }

    [Fact]
    public void Parse_host_with_imported_layout()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dashhost-include-" + Guid.NewGuid().ToString("N"));
        var layoutsDir = Path.Combine(dir, "layouts");
        Directory.CreateDirectory(layoutsDir);
        File.WriteAllText(
            Path.Combine(layoutsDir, "host-topbar.ds"),
            """
            module layout tb
            namespace Demo.HostTopbar
            scope host
            [ catalog nav ]
            """);

        const string text = """
            module host demo
            catalog "catalogs/demo.dashcatalog"
            import layouts from Demo.HostTopbar
            end host
            """;

        try
        {
            var host = DashSpecParser.ParseHost(text, dir);
            Assert.NotNull(host.ShellLayout);
            Assert.Equal(LayoutScope.Host, host.ShellLayout!.Value.ModuleScope.Value);
            Assert.Equal(["catalog", "nav"], host.ShellLayout!.Value.Rows[0]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Parse_host_with_flat_properties_and_catalog_assignment()
    {
        const string text = """
            module host demo

            catalog = "catalogs/demo.ds"
            language = "ru-RU"
            display_timezone = "Europe/Moscow"
            product_title = "Demo"
            catalog_label = "Отчёт"
            render = radzen
            surfaces = [help, settings, spec_dev]

            end host
            """;

        var host = DashSpecParser.ParseHost(text, @"D:\planet\dashspec");

        Assert.Equal("demo", host.Id);
        Assert.Equal("catalogs/demo.ds", host.CatalogPath);
        Assert.Equal("ru-RU", host.Configuration["language"]);
        Assert.Equal("Demo", host.Presentation["product_title"]);
        Assert.Equal("radzen", host.Presentation["render"]);
        Assert.Equal(["help", "settings", "spec_dev"], host.Surfaces);
    }

    [Fact]
    public void Parse_host_rejects_missing_catalog()
    {
        const string text = """
            module host empty
            end host
            """;

        var ex = Assert.Throws<DashSpecParseException>(() => DashSpecParser.ParseHost(text, null));
        Assert.Contains("catalog", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_host_rejects_color_scheme_as_a_host_setting()
    {
        // presentation/render-stack/effective-theme: theme is the stack's domain (dictionary, default, viewer token).
        const string text = """
            module host demo
            catalog = "catalogs/demo.ds"
            color_scheme = dark
            end host
            """;

        var ex = Assert.Throws<DashSpecParseException>(() => DashSpecParser.ParseHost(text, null));
        Assert.Contains("color_scheme", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
