using DashSpec.Execution.Runtime;
using DashSpec.Execution.Compilation;
using ExecutionDashSpecParser = DashSpec.Execution.Parsing.DashSpecParser;
using Xunit;

using DashSpec.Compiler.Contract;

namespace DashSpec.Execution.Compilation.Tests;

/// <summary>L2 compile contract tests (host/surface-blazor/separation-and-contract-testing B4 / language/document/import-namespaces import index).</summary>
public sealed class ReportCompilerCompileTests
{
    private static readonly string ImportFixtureDir = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "Fixtures",
        "import-project"));

    private static readonly string DemoSoakPath = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..", "..",
        "samples", "demo", "demo-soak.ds"));

    public ReportCompilerCompileTests() => ExecutionDashSpecParser.EnsureModuleParsersRegistered();

    [Fact]
    public void Compile_demo_project_rejects_legacy_include_envelope()
    {
        var specDir = Path.GetDirectoryName(DemoSoakPath)!;
        const string text = """
            module dashboard legacy_probe
                namespace Demo.Soak
                !include "diagrams/*.dashdiagram"
                runtime
                    manifest = "demo.toml"
                end runtime
                connect
                    use palette demo_apps
                end connect
                report
                    title = "Probe"
                end report
            end dashboard
            """;

        var compiler = new ReportCompiler();
        Assert.Throws<DashSpec.Execution.Runtime.DashSpecParseException>(() =>
            compiler.Compile(text, specDir, DashSpecParseOptions.Default));
    }

    [Fact]
    public void Compile_demo_soak_dashboard_via_project_index()
    {
        Assert.True(File.Exists(DemoSoakPath), $"Missing {DemoSoakPath}");
        var text = File.ReadAllText(DemoSoakPath);
        var specDir = Path.GetDirectoryName(DemoSoakPath)!;
        var compiler = new ReportCompiler();
        var result = compiler.Compile(text, specDir, DashSpecParseOptions.Default);

        Assert.Equal("demo_soak", result.Document.Id);
        Assert.Equal(13, result.Document.Cards.Count);
        Assert.True(result.Document.ResolvedModuleDiagrams.ContainsKey("demo_peak_kpi"));
        Assert.DoesNotContain(text, "!include", StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_import_project_rejects_legacy_include_when_index_disables_it()
    {
        const string text = """
            module section x
            !include "units/*.dashdiagram"
            runtime
            end runtime
            report
              card c as "C"
                view
                  diagram ref demo_activity_5min_line line
                  end line
                end view
              end card
            end report
            end section x
            """;

        var compiler = new ReportCompiler();
        Assert.Throws<DashSpec.Execution.Runtime.DashSpecParseException>(() =>
            compiler.Compile(text, ImportFixtureDir, DashSpecParseOptions.Default));
    }

    [Fact]
    public void WiringGraph_stores_modular_RowTypeOrigin_and_CompileUnits_splits_assemblies_by_unit()
    {
        var unitA = DashSpec.Modeling.Parse.Types.TypeProjector.parseTypesModule("""
            module types billing_types
            namespace Demo.Billing.Types
            type InvoiceRow
              string invoice_id
              decimal amount
            end type
            """);

        var unitB = DashSpec.Modeling.Parse.Types.TypeProjector.parseTypesModule("""
            module types usage_types
            namespace Demo.Usage.Types
            type SessionRow
              string user_id
              int duration_sec
            end type
            """);

        Assert.Single(unitA);
        Assert.Single(unitB);
        Assert.Equal("billing_types", unitA[0].Origin.UnitId);
        Assert.Equal("Demo.Billing.Types", unitA[0].Origin.Namespace.Value);
        Assert.Equal("DashSpec.TypedRows.billing_types", unitA[0].Origin.AssemblyName);

        Assert.Equal("usage_types", unitB[0].Origin.UnitId);
        Assert.Equal("Demo.Usage.Types", unitB[0].Origin.Namespace.Value);
        Assert.Equal("DashSpec.TypedRows.usage_types", unitB[0].Origin.AssemblyName);

        var tempDir = Path.Combine(Path.GetTempPath(), $"dashspec-typedrows-split-{Guid.NewGuid():N}");
        try
        {
            var results = TypedRowsCompiler.CompileUnits([unitA[0], unitB[0]], tempDir);
            Assert.Equal(2, results.Count);
            Assert.Contains(results, r => r.UnitId == "billing_types" && Path.GetFileName(r.AssemblyPath) == "DashSpec.TypedRows.billing_types.dll");
            Assert.Contains(results, r => r.UnitId == "usage_types" && Path.GetFileName(r.AssemblyPath) == "DashSpec.TypedRows.usage_types.dll");

            TypedRowsCompiler.LoadDirectory(tempDir);
            Assert.True(CompiledRowTypes.Contains("InvoiceRow"));
            Assert.True(CompiledRowTypes.Contains("Demo.Billing.Types.InvoiceRow"));
            Assert.True(CompiledRowTypes.Contains("billing_types:InvoiceRow"));
            Assert.True(CompiledRowTypes.Contains("SessionRow"));
            Assert.True(CompiledRowTypes.Contains("Demo.Usage.Types.SessionRow"));
            Assert.Equal("Demo.Billing.Types", CompiledRowTypes.TypeOf("InvoiceRow").Namespace);
            Assert.Equal("Demo.Usage.Types", CompiledRowTypes.TypeOf("SessionRow").Namespace);
            Assert.Same(CompiledRowTypes.TypeOf("InvoiceRow"), CompiledRowTypes.TypeOf("Demo.Billing.Types.InvoiceRow"));
            Assert.Same(CompiledRowTypes.TypeOf("InvoiceRow"), CompiledRowTypes.TypeOf("billing_types:InvoiceRow"));
            Assert.Equal("billing_types", CompiledRowTypes.TryGetOrigin("InvoiceRow")?.UnitId);
            Assert.Equal("usage_types", CompiledRowTypes.TryGetOrigin("SessionRow")?.UnitId);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }

        Assert.True(File.Exists(DemoSoakPath));
        var compiler = new ReportCompiler();
        var compiled = compiler.Compile(File.ReadAllText(DemoSoakPath), Path.GetDirectoryName(DemoSoakPath)!, DashSpecParseOptions.Default);
        Assert.NotEmpty(compiled.Document.WiringGraph.RowTypes);
        Assert.Contains(compiled.Document.WiringGraph.Nodes.Values, n => n.Kind == DashSpec.Modeling.Core.WiringNodeKind.RowType);
        Assert.Contains(compiled.Document.WiringGraph.Edges, e => e.Kind == DashSpec.Modeling.Core.WiringEdgeKind.TypeBind);
    }
}
