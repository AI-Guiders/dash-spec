using DashSpec.Execution.Compilation;
using ExecutionDashSpecParser = DashSpec.Execution.Parsing.DashSpecParser;
using FsharpDocument = DashSpec.Modeling.Parse.Document;
using Xunit;

using DashSpec.Compiler.Contract;

namespace DashSpec.Execution.Compilation.Tests;

/// <summary>
/// Assembled-view diagnostics (operator 2026-10-21: diagnostics must see what the runtime
/// sees). Sections validate through each importing root (merge + graph validation, attributed via
/// the graph's own ModulePath/CardIds edges); roots validate with the merge ON; orphan sections
/// keep the standalone composition; the corpus materializes once per member mtime revision.
/// </summary>
public sealed class DashSpecAssembledDiagnosticsTests
{
    const string CleanSectionBody = """
        report
          card c as "C"
            show flow
              shared -> [toolbar] chrome.card.c
            end show flow

            diagram ref main test_table

            data flow
              test_rows_tz [rows] -> [rows] main
              shared -> [shared] main
            end data flow
          end card
        end report
        """;

    const string BrokenSectionBody = """
        report
          card c as "C"
            diagram ref main test_table

            data flow
              test_rows_tz [rows] -> [rows] main
              shared -> [shared] main
            end data flow
          end card
        """;

    public DashSpecAssembledDiagnosticsTests() => ExecutionDashSpecParser.EnsureModuleParsersRegistered();

    [Fact]
    public void Section_with_borrowed_filter_is_clean_assembled_where_standalone_would_fail()
    {
        var corpus = CreateCorpus(CleanSectionBody);
        try
        {
            var sectionPath = Path.Combine(corpus, "borrowed.ds");
            var diagnostics = DashSpecDiagnosticService.ValidateFile(sectionPath, corpus);

            // The root declares `shared`; the section only borrows it. Standalone would fail
            // ("more than one flow input" — the borrowed link falls into ModuleFlow); the
            // assembled view is the runtime truth and passes clean.
            Assert.DoesNotContain(diagnostics, d => d.Severity == DashSpecDiagnosticSeverity.Error);
        }
        finally
        {
            Cleanup(corpus);
        }
    }

    [Fact]
    public void Section_with_conflicting_redeclaration_reports_the_merge_error()
    {
        var corpus = CreateCorpus("""
            report
              filters
                | id     | bind  | column   | label  | widget | ref | range |
                | shared | field | conflict | Shared | -      | -   | -     |
              end filters

              card c as "C"
                diagram ref main test_table

                data flow
                  test_rows_tz [rows] -> [rows] main
                  shared -> [shared] main
                end data flow
              end card
            end report
            """);
        try
        {
            var sectionPath = Path.Combine(corpus, "borrowed.ds");
            var diagnostics = DashSpecDiagnosticService.ValidateFile(sectionPath, corpus);

            // Same name as the root's filter, different column — the merge raises; the
            // error only exists in the assembled view and must reach the section file.
            Assert.Contains(diagnostics, d =>
                d.Severity == DashSpecDiagnosticSeverity.Error
                && d.Message.Contains("redeclares filter 'shared'", StringComparison.Ordinal));
        }
        finally
        {
            Cleanup(corpus);
        }
    }

    [Fact]
    public void Root_diagnostics_fail_when_an_imported_section_module_is_broken()
    {
        var corpus = CreateCorpus(BrokenSectionBody);
        try
        {
            var rootPath = Path.Combine(corpus, "root.ds");
            var diagnostics = DashSpecDiagnosticService.ValidateFile(rootPath, corpus);

            // The section module ends without `end report` — the runtime merge fails, so the
            // root's own diagnostics must fail too (the assembled view, merge ON).
            Assert.Contains(diagnostics, d => d.Severity == DashSpecDiagnosticSeverity.Error);
        }
        finally
        {
            Cleanup(corpus);
        }
    }

    [Fact]
    public void Orphan_section_falls_back_to_standalone_with_a_warning()
    {
        var corpus = CreateCorpus(CleanSectionBody);
        try
        {
            // Remove the root: nobody imports Test.Sections anymore.
            File.Delete(Path.Combine(corpus, "root.ds"));

            var sectionPath = Path.Combine(corpus, "borrowed.ds");
            var diagnostics = DashSpecDiagnosticService.ValidateFile(sectionPath, corpus);

            // Standalone composition: the borrowed `shared` is not a local filter, so the
            // flow link falls into ModuleFlow and collides — the standalone error plus
            // the orphan warning (not imported by any root).
            Assert.Contains(diagnostics, d =>
                d.Severity == DashSpecDiagnosticSeverity.Error
                && d.Message.Contains("more than one flow input", StringComparison.Ordinal));
            Assert.Contains(diagnostics, d =>
                d.Severity == DashSpecDiagnosticSeverity.Warning
                && d.Message.Contains("not imported by any root", StringComparison.Ordinal));
        }
        finally
        {
            Cleanup(corpus);
        }
    }

    [Fact]
    public void Corpus_materializes_once_and_rematerializes_on_member_change()
    {
        var corpus = CreateCorpus(CleanSectionBody);
        try
        {
            var first = DashSpecCompilerServicesHost.GetCorpus(corpus);
            var second = DashSpecCompilerServicesHost.GetCorpus(corpus);
            Assert.Same(first, second);

            // The assembled root compiles lazily and stays cached.
            var rootPath = Path.Combine(corpus, "root.ds");
            Assert.True(first.TryGetAssembledRoot(rootPath, out var documentA, out var errorA, out _));
            Assert.Null(errorA);
            Assert.True(first.TryGetAssembledRoot(rootPath, out var documentB, out var errorB, out _));
            Assert.Null(errorB);
            Assert.Same(documentA, documentB);

            // A member edit bumps an mtime — the next call materializes a fresh corpus.
            var sectionPath = Path.Combine(corpus, "borrowed.ds");
            File.SetLastWriteTimeUtc(sectionPath, DateTime.UtcNow.AddSeconds(5));
            var third = DashSpecCompilerServicesHost.GetCorpus(corpus);
            Assert.NotSame(first, third);

            // The fresh corpus reassembles with the same runtime truth.
            Assert.True(third.TryGetAssembledRoot(rootPath, out var documentC, out var errorC, out _));
            Assert.Null(errorC);
        }
        finally
        {
            Cleanup(corpus);
            DashSpecCompilerServicesHost.Invalidate(corpus);
        }
    }

    [Fact]
    public void Embedded_self_monitoring_report_compiles_and_builds_slot_plane()
    {
        var compiler = new ReportCompiler();
        var text = compiler.ReadEmbeddedUnit("stdlib/monitoring/self_monitoring.ds");
        Assert.False(string.IsNullOrWhiteSpace(text));

        var tempDir = Path.Combine(Path.GetTempPath(), "dspec-selfmon-" + Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        try
        {
            var specFullPath = Path.Combine(tempDir, "self_monitoring.ds");
            var ok = PrecompiledReportBundle.TryGetOrCompile(
                text,
                specFullPath,
                tempDir,
                compiler,
                () => DashSpec.Compiler.Contract.DashSpecParseOptions.Default,
                out var compiled);

            Assert.True(ok);
            Assert.Equal("host-telemetry.runtime.toml", compiled.EntryRuntimePath);
            Assert.Equal(12, compiled.Document.Cards.Count);
            Assert.NotNull(compiled.SlotPlane);
            var boardSlots = compiled.SlotPlane.Boards.Values.First(s => s.Count > 0);
            Assert.Equal(12, boardSlots.Count);
            Assert.True(DashSpec.Execution.Runtime.CompiledRowTypes.Contains("TelemetryQueryRow"));
            Assert.True(DashSpec.Execution.Runtime.CompiledRowTypes.Contains("TelemetryLogRow"));

            var schema = new DashSpec.Abstractions.Data.RowTypeSchema("TelemetryMetricKpiRow", [
                new DashSpec.Abstractions.Data.RowFieldSchema("WorkingSetMb", DashSpec.Abstractions.Data.DashPrimitiveKind.Decimal, true),
                new DashSpec.Abstractions.Data.RowFieldSchema("ManagedHeapMb", DashSpec.Abstractions.Data.DashPrimitiveKind.Decimal, true),
            ]);
            var batch = DashSpec.Abstractions.Data.TypedRowBatch.Create(
                schema,
                [[DashSpec.Abstractions.Data.DashValue.FromDecimal(231.89999389648438m), DashSpec.Abstractions.Data.DashValue.FromDecimal(31.700000762939453m)]]);
            var rounded = DashSpec.Execution.Runtime.DataFlowCardDataPipeline.ApplyTransforms(
                compiled.Document,
                compiled.Document.Cards.First(c => c.Id == "kpi_working_set"),
                batch);
            Assert.Equal(231.9m, rounded[0].Get("WorkingSetMb").AsDecimal());
            Assert.Equal(31.7m, rounded[0].Get("ManagedHeapMb").AsDecimal());

            Assert.True(compiled.Document.ResolvedDocumentation.TryGetValue("kpi_working_set", out var kpiDoc));
            Assert.Contains("Working Set", kpiDoc!.Markdown);
            Assert.True(compiled.Document.ResolvedDocumentation.TryGetValue(
                DashSpec.Modeling.Parse.Syntax.LanguageObjectRefModule.ofKindAndId(
                    DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.Card,
                    "KPI_WORKING_SET"),
                out var kpiByTypedRef));
            Assert.Equal(kpiDoc.Target, kpiByTypedRef!.Target);
            Assert.True(compiled.Document.ResolvedDocumentation.TryGetValue("TelemetryQueryRow", out var rowDoc));
            Assert.Contains("query_telemetry", rowDoc!.Markdown);
            var wsFromGraph = DashSpecDocGenerator.BuildWorkspaceCatalogFromResolvedDocs(compiled.Document.ResolvedDocumentation, "ru-RU");
            Assert.NotEmpty(wsFromGraph.Sections);

            var stdlibCat = DashSpecDocGenerator.BuildStdlibCatalog("ru-RU");
            Assert.True(stdlibCat.SymbolIndex.TryGetValue("round", out var roundDoc));
            Assert.Contains("decimal", roundDoc.Markdown);
            Assert.Contains("<p>", roundDoc.RenderedHtml);
            Assert.Equal("runtime", DashSpecDocGenerator.TryGetSymbolTag(roundDoc, "locality"));
            Assert.True(stdlibCat.SymbolIndex.TryGetValue("unit.flow", out var flowUnitDoc));
            Assert.Equal("consumer", DashSpecDocGenerator.TryGetSymbolTag(flowUnitDoc, "role"));
            Assert.NotEmpty(flowUnitDoc.Children);
            Assert.True(stdlibCat.SymbolIndex.TryGetValue("DateTime", out var dtTypeDoc));
            Assert.Equal("type", dtTypeDoc.Kind);
            var md = DashSpecDocGenerator.RenderMarkdown(stdlibCat);
            Assert.Contains("module transform round", md);

            var book = DashSpecDocGenerator.BuildDocumentationBook(tempDir, "ru-RU");
            Assert.Equal("dashspec_manual", book.Id);
            Assert.Equal("doxygen_doc", book.Template.Id);
            Assert.Equal(["tree", "article", "toc"], book.ShellSlots);
            Assert.True(book.Pages.Count >= 8);
            var unitsPage = book.Pages.First(p => p.Id == "language_units");
            Assert.Equal(3, unitsPage.SymbolSections.Count); // declaration, consumer, root
            var transformsPage = book.Pages.First(p => p.Id == "dataflow_transforms");
            Assert.Equal(2, transformsPage.SymbolSections.Count); // database, runtime
            var templatesPage = book.Pages.First(p => p.Id == "workbench_templates");
            Assert.NotEmpty(templatesPage.SymbolSections[0].Units);
            var rulesPage = book.Pages.First(p => p.Id == "compiler_rules");
            Assert.Equal(3, rulesPage.SymbolSections.Count); // error, warning, info
        }
        finally
        {
            Cleanup(tempDir);
        }
    }

    [Fact]
    public void Flow_type_check_diagnostics_reach_the_assembled_root()
    {
        var corpus = CreateCorpus(CleanSectionBody);
        try
        {
            // The flow module declares TestRow on a summarize whose inferred output is
            // {name, value} — DFLOW010 must surface in the assembled root validation too,
            // not only in the editor's per-file flow validation.
            var flowPath = Path.Combine(corpus, "flow.ds");
            File.WriteAllText(
                flowPath,
                File.ReadAllText(flowPath).Replace(
                    "transform use to_zone { zone = UTC+3 }",
                    "transform use summarize { by = name }"));

            var rootPath = Path.Combine(corpus, "root.ds");
            File.WriteAllText(
                rootPath,
                File.ReadAllText(rootPath).Replace(
                    "import sections from Test.Sections",
                    "import sections from Test.Sections\nimport types from Test.Types\nimport flows from Test.Flows"));

            var diagnostics = DashSpecDiagnosticService.ValidateFile(rootPath, corpus);

            Assert.Contains(diagnostics, d => d.Message.Contains("[DFLOW010]", StringComparison.Ordinal));
        }
        finally
        {
            Cleanup(corpus);
        }
    }

    string CreateCorpus(string sectionBody)
    {
        var dir = Path.Combine(Path.GetTempPath(), "dspec-assembled-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);

        File.WriteAllText(Path.Combine(dir, "test.toml"), "# stub manifest\n");
        File.WriteAllText(Path.Combine(dir, "types.ds"), """
            module types test_types
            namespace Test.Types

            type TestRow
              optional string name
              optional int count
            end type
            """);
        File.WriteAllText(Path.Combine(dir, "flow.ds"), """
            module flow test_flow
            namespace Test.Flows

            import types from Test.Types

            source test_src {
              use provider infer
              from view test.v_rows
              ports
                default output raw
                output stream raw: TestRow
              end ports
            }

            transformer test_rows_tz {
              ports
                default input raw
                default output rows
                input stream raw: TestRow
                output stream rows: TestRow
              end ports
              transform use to_zone { zone = UTC+3 }
            }

            test_src [raw] -> [raw] test_rows_tz

            end flow
            """);
        File.WriteAllText(Path.Combine(dir, "diagram.ds"), """
            module diagram test_table
            namespace Test.Diagrams

            table
              columns
                | id   | format | label | sorting |
                | name | -      | Name  | ASC     |
              end columns
            end table
            """);
        File.WriteAllText(Path.Combine(dir, "borrowed.ds"), $"""
            module section borrowed
            namespace Test.Sections

            import types from Test.Types
            import flows from Test.Flows
            import diagrams from Test.Diagrams

            runtime
              manifest = "test.toml"
            end runtime

            {sectionBody}
            end section
            """);
        File.WriteAllText(Path.Combine(dir, "root.ds"), """
            module dashboard test_root
            namespace Test.Root

            import sections from Test.Sections

            runtime
              manifest = "test.toml"
            end runtime

            report
              title = "Test Root"

              filters
                | id     | bind  | column | label  | widget | ref | range |
                | shared | field | shared | Shared | -      | -   | -     |
              end filters

              section borrowed as "Borrowed"
            end report
            end dashboard
            """);

        return dir;
    }

    static void Cleanup(string dir)
    {
        try
        {
            Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // ignore — temp dirs
        }
    }
}
