using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace DashSpec.Architecture.Tests;

public sealed class LayerDependencyTests
{
    private static readonly Assembly HostAssembly = typeof(DashSpec.Host.Configuration.HostServiceCollectionExtensions).Assembly;
    private static readonly Assembly PresentationAssembly = typeof(DashSpec.Presentation.Filters.FilterLargeListOptions).Assembly;
    private static readonly Assembly RuntimeAssembly = typeof(DashSpec.Execution.Runtime.LabelFormat).Assembly;
    private static readonly Assembly VizAssembly = typeof(DashSpec.Viz.CardRenderResult).Assembly;
    private static readonly Assembly FiltersAssembly = typeof(DashSpec.Filters.FilterWidgetRenderContext).Assembly;
    private static readonly Assembly CompilationAssembly = typeof(DashSpec.Execution.Compilation.ReportCompiler).Assembly;
    private static readonly Assembly SurfaceBlazorAssembly = typeof(DashSpec.Surface.Blazor.Configuration.ViewerSurfaceServiceCollectionExtensions).Assembly;
    private static readonly Assembly CompositionAssembly = typeof(DashSpec.Composition.ViewerPluginHost).Assembly;

    [Fact]
    public void Host_must_not_reference_Presentation()
    {
        var result = Types.InAssembly(HostAssembly)
            .ShouldNot()
            .HaveDependencyOn("DashSpec.Presentation")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    /// <summary>
    /// ADR-0103: поверхность читает F#-IR напрямую (модель — SSOT), но не разбирает
    /// и не компилирует текст сама — всё чтение/парсинг .ds идёт только через плагин
    /// компилятора (<c>IReportCompiler</c> / <c>language_ds</c>).
    /// </summary>
    [Fact]
    public void Host_must_not_parse_or_compile_dashspec()
    {
        var result = Types.InAssembly(HostAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "DashSpec.Execution.Parsing.DashSpecParser",
                "DashSpec.Execution.Parsing.CatalogReader",
                "DashSpec.Modeling.Parse.UnitProjector",
                "DashSpec.Modeling.Parse.Lexing",
                "DashSpec.Modeling.Parse.Syntax",
                "DashSpec.Modeling.Parse.Document.DashSpecCompiler",
                "DashSpec.Modeling.Parse.Document.DashboardComposer",
                "DashSpec.Modeling.Parse.Document.DashboardParser",
                "DashSpec.Modeling.Parse.Document.DocumentProjector",
                "DashSpec.Modeling.Parse.Document.TabParser",
                "DashSpec.Modeling.Parse.Catalog.CatalogParser")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Execution_Runtime_must_not_reference_Host()
    {
        var result = Types.InAssembly(RuntimeAssembly)
            .ShouldNot()
            .HaveDependencyOn("DashSpec.Host")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Viz_must_not_reference_Host()
    {
        var result = Types.InAssembly(VizAssembly)
            .ShouldNot()
            .HaveDependencyOn("DashSpec.Host")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Filters_must_not_reference_Host()
    {
        var result = Types.InAssembly(FiltersAssembly)
            .ShouldNot()
            .HaveDependencyOn("DashSpec.Host")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Execution_Runtime_must_not_reference_SqlClient()
    {
        var result = Types.InAssembly(RuntimeAssembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.Data.SqlClient")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }
    [Fact]
    public void Execution_Compilation_must_not_reference_AspNetCore()
    {
        var result = Types.InAssembly(CompilationAssembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Execution_Runtime_must_not_reference_AspNetCore()
    {
        var result = Types.InAssembly(RuntimeAssembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Surface_Blazor_must_not_reference_Host()
    {
        var result = Types.InAssembly(SurfaceBlazorAssembly)
            .ShouldNot()
            .HaveDependencyOn("DashSpec.Host")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Composition_must_not_reference_Host()
    {
        var result = Types.InAssembly(CompositionAssembly)
            .ShouldNot()
            .HaveDependencyOn("DashSpec.Host")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    /// <summary>
    /// ADR-0117: the composition kernel does not OWN a UI dependency — no FrameworkReference,
    /// no AspNetCore package in its csproj, no AspNetCore types in its code. The transitive
    /// closure still reaches AspNetCore by design (builtin viz plugins are Razor libraries;
    /// DashSpec.Viz/Filters render contexts are Blazor-shaped) — that layer split is out of
    /// this ADR's scope, so the guard asserts ownership, not closure.
    /// </summary>
    [Fact]
    public void Composition_must_not_own_AspNetCore_dependency()
    {
        var repoRoot = FindRepoRoot();
        var csproj = Path.Combine(repoRoot, "src", "DashSpec.Composition", "DashSpec.Composition.csproj");
        Assert.True(File.Exists(csproj), $"csproj not found: {csproj}");
        Assert.DoesNotContain("AspNetCore", File.ReadAllText(csproj), StringComparison.OrdinalIgnoreCase);

        var kernelCs = Directory.EnumerateFiles(
            Path.Combine(repoRoot, "src", "DashSpec.Composition"),
            "*.cs", SearchOption.AllDirectories);
        foreach (var file in kernelCs)
        {
            Assert.DoesNotContain(
                "Microsoft.AspNetCore",
                File.ReadAllText(file),
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Surface_Blazor_and_Composition_must_not_reference_Radzen()
    {
        var surfaceResult = Types.InAssembly(SurfaceBlazorAssembly)
            .ShouldNot()
            .HaveDependencyOnAny("Radzen", "Radzen.Blazor", "DashSpec.Plugin.Viz.RadzenUI", "DashSpec.Stack.Radzen")
            .GetResult();
        Assert.True(surfaceResult.IsSuccessful, string.Join("; ", surfaceResult.FailingTypeNames ?? []));

        var compositionResult = Types.InAssembly(CompositionAssembly)
            .ShouldNot()
            .HaveDependencyOnAny("Radzen", "Radzen.Blazor", "DashSpec.Plugin.Viz.RadzenUI", "DashSpec.Stack.Radzen")
            .GetResult();
        Assert.True(compositionResult.IsSuccessful, string.Join("; ", compositionResult.FailingTypeNames ?? []));
    }

    [Fact]
    public void Surface_Blazor_and_Host_must_not_reference_CommandPlane()
    {
        var surfaceResult = Types.InAssembly(SurfaceBlazorAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "AIGuiders.Platform.Execution.CommandPlane",
                "AIGuiders.Platform.Authoring.Command.Catalog",
                "AIGuiders.Platform.Modeling.Gdl.Command",
                "DashSpec.Plugin.Commands")
            .GetResult();
        Assert.True(surfaceResult.IsSuccessful, string.Join("; ", surfaceResult.FailingTypeNames ?? []));

        var hostResult = Types.InAssembly(HostAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "AIGuiders.Platform.Execution.CommandPlane",
                "AIGuiders.Platform.Authoring.Command.Catalog",
                "AIGuiders.Platform.Modeling.Gdl.Command",
                "DashSpec.Plugin.Commands")
            .GetResult();
        Assert.True(hostResult.IsSuccessful, string.Join("; ", hostResult.FailingTypeNames ?? []));
    }

    [Fact]
    public void Host_must_not_contain_Pages_razor_files()
    {
        var repoRoot = FindRepoRoot();
        var hostPagesDir = Path.Combine(repoRoot, "src", "DashSpec.Host", "Components", "Pages");
        var pages = Directory.Exists(hostPagesDir)
            ? Directory.EnumerateFiles(hostPagesDir, "*.razor", SearchOption.AllDirectories).ToList()
            : [];
        Assert.Empty(pages);
    }

    [Fact]
    public void Viz_must_not_contain_DocPortal_or_Admin_types()
    {
        var vizTypes = VizAssembly.GetTypes()
            .Where(t => t.Name.Contains("DocPortal", StringComparison.OrdinalIgnoreCase)
                     || t.Name.Contains("Admin", StringComparison.OrdinalIgnoreCase))
            .Select(t => t.FullName)
            .ToList();
        Assert.Empty(vizTypes);
    }

    [Fact]
    public void Surface_Blazor_must_not_reference_Portal_or_Admin_plugins()
    {
        var result = Types.InAssembly(SurfaceBlazorAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "DashSpec.Plugin.Portal.Radzen",
                "DashSpec.Plugin.Portal.Builtins",
                "DashSpec.Plugin.Admin.Radzen",
                "DashSpec.Plugin.Admin.Builtins")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Composition_must_not_reference_UI_plugins()
    {
        var referencedAssemblies = CompositionAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => n.StartsWith("DashSpec.Plugin.", StringComparison.OrdinalIgnoreCase)
                     || n.StartsWith("DashSpec.Stack.", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.Empty(referencedAssemblies);
    }

    [Fact]
    public void Modeling_Parse_must_have_zero_ModuleParser_types_and_UI_layers_must_not_reference_parsers()
    {
        var parseAssembly = typeof(DashSpec.Modeling.Parse.UnitProjector).Assembly;
        var moduleParserTypes = parseAssembly
            .GetTypes()
            .Where(t => t.Name.EndsWith("ModuleParser", StringComparison.Ordinal))
            .Select(t => t.FullName ?? t.Name)
            .ToArray();

        Assert.Empty(moduleParserTypes);

        var forbiddenParsers = parseAssembly
            .GetTypes()
            .Where(t => t.FullName is not null &&
                        (t.Name.EndsWith("Projector", StringComparison.Ordinal) ||
                         t.Name.EndsWith("Parser", StringComparison.Ordinal)))
            .Select(t => t.FullName!)
            .ToArray();

        Assert.NotEmpty(forbiddenParsers);

        var assembliesToCheck = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a =>
            {
                var n = a.GetName().Name ?? string.Empty;
                return n is "DashSpec.Host"
                         or "DashSpec.Surface.Blazor"
                         or "DashSpec.Presentation"
                         or "DashSpec.Viz"
                         or "DashSpec.Filters"
                         or "DashSpec.Portal"
                         or "DashSpec.Admin"
                    || n.StartsWith("DashSpec.Plugin.Viz.", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("DashSpec.Plugin.Filter.", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("DashSpec.Plugin.Portal.", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("DashSpec.Plugin.Admin.", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("DashSpec.Stack.", StringComparison.OrdinalIgnoreCase);
            })
            .ToArray();

        foreach (var asm in assembliesToCheck)
        {
            var result = Types.InAssembly(asm)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenParsers)
                .GetResult();
            Assert.True(result.IsSuccessful, $"{asm.GetName().Name}: " + string.Join("; ", result.FailingTypeNames ?? []));
        }
    }

    [Fact]
    public void Admin_book_compiles_from_stdlib_ds_with_localized_texts_and_zero_legacy_strings()
    {
        var ruTexts = DashSpec.Modeling.Parse.Texts.SurfaceTextCatalog.ForLanguage("ru-RU");
        var enTexts = DashSpec.Modeling.Parse.Texts.SurfaceTextCatalog.ForLanguage("en-US");

        var ruBook = DashSpec.Admin.AdminSectionCatalog.BuildBook(ruTexts);
        var enBook = DashSpec.Admin.AdminSectionCatalog.BuildBook(enTexts);

        Assert.Equal("Настройки", ruBook.Title);
        Assert.Equal("Settings", enBook.Title);
        Assert.Equal(7, ruBook.Sections.Count);
        Assert.Equal(7, enBook.Sections.Count);

        foreach (var sec in ruBook.Sections.Concat(enBook.Sections))
        {
            Assert.DoesNotContain(".dashhost", sec.Description, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(".dashcatalog", sec.Description, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("remark ", sec.Description, StringComparison.OrdinalIgnoreCase);
            foreach (var f in sec.Fields)
            {
                Assert.DoesNotContain(".dashhost", f.Hint, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(".dashcatalog", f.Label, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("[[links]]", f.Hint, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("remark ", f.Label, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DashSpec.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.True(dir is not null, "DashSpec.slnx not found upward from test bin");
        return dir!.FullName;
    }
}
