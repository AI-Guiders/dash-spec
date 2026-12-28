using DashSpec.Execution.Compilation;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class DashSpecEditorIntelligenceTests
    : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dashspec-lrc-" + Guid.NewGuid().ToString("N"));

    public DashSpecEditorIntelligenceTests()
    {
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void GetCompletions_diagram_context_uses_workspace_index()
    {
        var index = new DashSpecWorkspaceIndex();
        index.RegisterDiagram("sales_chart", Path.Combine(Path.GetTempPath(), "sales.dashdiagram"));

        var text = """
            module dashboard demo
              diagram sa
            end dashboard
            """;

        var items = DashSpecEditorIntelligence.GetCompletions(
            "demo.dashspec",
            text,
            line: 2,
            column: 14,
            index);

        Assert.Contains(items, item => item.Label.Equals("sales_chart", StringComparison.Ordinal));
    }

    [Fact]
    public void GetCompletions_diagram_ref_slot_form_completes_diagram_ids()
    {
        var index = new DashSpecWorkspaceIndex();
        index.RegisterDiagram("lus_users_app_list", Path.Combine(Path.GetTempPath(), "app-list.ds"));

        var text = """
            module section users
            report
              card app_users as "Apps"
                diagram ref products lus_us
              end card
            end report
            end section
            """;

        // The living slot-ref form: `diagram ref <slot> <id prefix…>`.
        var items = DashSpecEditorIntelligence.GetCompletions(
            "users.ds",
            text,
            line: 4,
            column: 44,
            index);

        Assert.Contains(items, item => item.Label.Equals("lus_users_app_list", StringComparison.Ordinal));
    }

    [Fact]
    public void GetCompletions_use_flow_completes_flow_ids()
    {
        var index = new DashSpecWorkspaceIndex();
        // prefix "Lic" must match the registered id — BuildIdItems filters StartsWith(prefix)
        index.RegisterUnit(new DashSpecUnitDeclaration("flow", "LicenseReport", Path.Combine(Path.GetTempPath(), "demo-report.ds"), 1));

        var text = """
            module section users
            report
              card app_users as "Apps"
                connect
                  use flow Lic
                end connect
              end card
            end report
            end section
            """;

        var items = DashSpecEditorIntelligence.GetCompletions(
            "users.ds",
            text,
            line: 5,
            column: 31,
            index);

        Assert.Contains(items, item => item.Label.Equals("LicenseReport", StringComparison.Ordinal));
    }

    [Fact]
    public void GetCompletions_keyword_prefix_filters_dashboard_tokens()
    {
        var text = "module dashboard demo\nend dashboard\n";
        var items = DashSpecEditorIntelligence.GetCompletions("demo.dashspec", text, line: 1, column: 2);
        Assert.Contains(items, item => item.Label.Equals("module", StringComparison.Ordinal) && item.InsertText.Equals("module", StringComparison.Ordinal));
    }

    [Fact]
    public void Scan_registers_every_module_kind_with_line_and_namespace()
    {
        Write("flows/demo-report.ds", """
            module flow EventsReport
            namespace EventsReport

            source fixture_src {
              from view dbo.t
            }
            """);
        Write("diagrams/overview/app-list.ds", """
            module diagram lus_users_app_list
            namespace Demo.Users.Diagrams

            table
              columns = app_name
            end table
            """);
        var dashboard = Write("demo-users.ds", """
            module section users
            namespace Demo.Users

            report
              title = "Пользователи"
            end report
            """);

        var index = DashSpecWorkspaceIndex.Scan(_dir);

        Assert.Equal(3, index.Units.Count);
        var flow = index.UnitsById["EventsReport"];
        Assert.Equal("flow", flow.Kind);
        Assert.Equal(1, flow.Line);
        Assert.Contains(index.UnitsByNamespace["EventsReport"], u => u.Path == flow.Path);

        var diagram = index.UnitsById["lus_users_app_list"];
        Assert.Equal("diagram", diagram.Kind);
        Assert.Equal("Demo.Users.Diagrams", diagram.Namespace);
        Assert.EndsWith("app-list.ds", diagram.Path.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);

        var section = index.UnitsById["users"];
        Assert.Equal("section", section.Kind);
        Assert.True(File.Exists(section.Path));
        Assert.Equal(dashboard, section.Path, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryGetDefinition_resolves_diagram_flow_and_namespace_across_files()
    {
        var flowPath = Write("flows/demo-report.ds", """
            module flow EventsReport
            namespace EventsReport
            """);
        var diagramPath = Write("diagrams/app-list.ds", """
            module diagram lus_users_app_list
            namespace Demo.Users.Diagrams
            """);
        Write("demo-users.ds", """
            module section users
            namespace Demo.Users

            import diagrams from Demo.Users.Diagrams
            import flows from EventsReport

            report
              card app_users as "Apps"
                connect
                  use flow EventsReport
                end connect
                diagram ref products lus_users_app_list
              end card
            end report
            """);

        var index = DashSpecWorkspaceIndex.Scan(_dir);
        var path = Path.Combine(_dir, "demo-users.ds");
        var text = File.ReadAllText(path);

        // `diagram ref <slot> <id>` → the diagram module file.
        var diagramDef = DashSpecEditorIntelligence.TryGetDefinition(
            path, text, line: 12, column: 30, index);
        Assert.NotNull(diagramDef);
        Assert.Equal(
            diagramPath.Replace('\\', '/'),
            diagramDef.FilePath.Replace('\\', '/'),
            StringComparer.OrdinalIgnoreCase);

        // `use flow <id>` → the flow module file.
        var flowDef = DashSpecEditorIntelligence.TryGetDefinition(
            path, text, line: 10, column: 18, index);
        Assert.NotNull(flowDef);
        Assert.Equal(
            flowPath.Replace('\\', '/'),
            flowDef.FilePath.Replace('\\', '/'),
            StringComparer.OrdinalIgnoreCase);

        // `import flows from <Namespace>` → the unit file declaring the namespace.
        var nsDef = DashSpecEditorIntelligence.TryGetDefinition(
            path, text, line: 5, column: 24, index);
        Assert.NotNull(nsDef);
        Assert.Equal(
            flowPath.Replace('\\', '/'),
            nsDef.FilePath.Replace('\\', '/'),
            StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void FindWorkspaceUsages_finds_diagram_usages_across_files()
    {
        Write("diagrams/app-list.ds", """
            module diagram lus_users_app_list
            namespace Demo.Users.Diagrams
            """);
        Write("demo-users.ds", """
            module section users

            report
              card app_users as "Apps"
                diagram ref products lus_users_app_list
              end card
              card vendor_users as "Vendors"
                diagram ref vendors lus_users_vendor_list
              end card
            end report
            """);

        var index = DashSpecWorkspaceIndex.Scan(_dir);

        var usages = DashSpecEditorIntelligence.FindWorkspaceUsages("lus_users_app_list", index);

        Assert.Equal(2, usages.Count);
        Assert.Contains(usages, u => u.Path.Replace('\\', '/').EndsWith("diagrams/app-list.ds", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(usages, u => u.Path.Replace('\\', '/').EndsWith("demo-users.ds", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GetCompletions_inside_typed_ast_containers_returns_scope_specific_suggestions()
    {
        var text = """
            module flow LicenseFlow
            namespace Demo.Flows

            transformer by_hour {
              
            }
            end flow
            """;

        // Inside `transformer by_hour { ... }` (line 5) -> suggests single-token statement starters (`ports`, `transform`, `end`)
        var inTransformer = DashSpecEditorIntelligence.GetCompletions("flow.ds", text, line: 5, column: 3);
        Assert.Contains(inTransformer, i => i.Label == "ports" && i.InsertText == "ports");
        Assert.Contains(inTransformer, i => i.Label == "transform" && i.InsertText == "transform");
        Assert.All(inTransformer, i => Assert.Equal(i.Label, i.InsertText));

        // Inside `ports` block after `default ` -> suggests ONLY `input` and `output` (single tokens!)
        var portsText = """
            module flow LicenseFlow
            transformer by_hour {
              ports {
                input stream raw_events: EventRow
                output stream hourly_rows: HourlyRow
                default 
              }
            }
            end flow
            """;
        var afterDefault = DashSpecEditorIntelligence.GetCompletions("flow.ds", portsText, line: 6, column: 13);
        Assert.Equal(2, afterDefault.Count);
        Assert.Contains(afterDefault, i => i.Label == "input" && i.InsertText == "input");
        Assert.Contains(afterDefault, i => i.Label == "output" && i.InsertText == "output");

        // After `default input ` -> suggests ONLY declared input port names (`raw_events`)
        var portsAfterInput = """
            module flow LicenseFlow
            transformer by_hour {
              ports {
                input stream raw_events: EventRow
                output stream hourly_rows: HourlyRow
                default input 
              }
            }
            end flow
            """;
        var afterDefaultInput = DashSpecEditorIntelligence.GetCompletions("flow.ds", portsAfterInput, line: 6, column: 19);
        Assert.Single(afterDefaultInput);
        Assert.Equal("raw_events", afterDefaultInput[0].Label);
        Assert.Equal("raw_events", afterDefaultInput[0].InsertText);

        var diagText = """
            module diagram sample_bar
            namespace Demo.Diagrams

            bar
              
            end bar
            end diagram
            """;

        // Inside `bar ... end bar` (line 5) -> suggests chartDiagram PropertySchemas keys as single tokens
        var inBar = DashSpecEditorIntelligence.GetCompletions("bar.ds", diagText, line: 5, column: 3);
        Assert.Contains(inBar, i => i.Label == "category" && i.InsertText == "category");
        Assert.Contains(inBar, i => i.Label == "value" && i.InsertText == "value");
        Assert.All(inBar, i => Assert.Equal(i.Label, i.InsertText));
    }

    [Fact]
    public void ValidateText_ReportsExactLine_ForMalformedDefaultPortInFlowModule()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"dashspec-flowdiag-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var flowPath = Path.Combine(tempRoot, "activity.ds");
            var brokenFlowText = """
                module flow DemoActivity
                namespace Demo.Flows

                transformer five_minute_bucket_tz {
                  ports {
                    input stream raw: ActivityRow
                    output stream rows: ActivityRow
                    default raw
                  }
                }

                end flow
                """;

            var diagnostics = DashSpecDiagnosticService.ValidateText(
                brokenFlowText,
                flowPath,
                tempRoot);

            Assert.NotEmpty(diagnostics);
            var first = diagnostics[0];
            // 0-based line 7 is `    default raw` (1-based line 8)
            Assert.Equal(7, first.Line);
            Assert.Contains("Unexpected 'raw' after 'default' (expected 'input' or 'output')", first.Message, StringComparison.OrdinalIgnoreCase);

            var demoFlow = Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..",
                "samples", "demo", "flows", "demo-report.ds");
            if (File.Exists(demoFlow))
            {
                var fullFlowPath = Path.GetFullPath(demoFlow);
                var validDiags = DashSpecDiagnosticService.ValidateFile(fullFlowPath);
                Assert.True(validDiags.Count == 0, $"Expected 0 diagnostics on demo-report.ds, got: {string.Join(" | ", validDiags.Select(d => d.Message))}");
            }
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}

