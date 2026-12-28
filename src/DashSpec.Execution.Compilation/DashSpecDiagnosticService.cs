using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using FsharpDocument = DashSpec.Modeling.Parse.Document;


using DashSpec.Compiler.Contract;

namespace DashSpec.Execution.Compilation;

public static class DashSpecDiagnosticService
{
    public static IReadOnlyList<DashSpecDiagnostic> ValidateFile(
        string path,
        string? specDirectory = null,
        DashSpecParseOptions? parseOptions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        parseOptions ??= DashSpecParseOptions.Editor;
        if (!File.Exists(path))
        {
            return
            [
                new DashSpecDiagnostic(0, 0, 0, 1, $"File not found: {path}"),
            ];
        }

        var text = File.ReadAllText(path);
        var directory = specDirectory ?? DashSpec.Modeling.Parse.Project.DashSpecProjectLocator.resolveProjectRoot(path);
        return ValidateText(text, path, directory, parseOptions);
    }

    public static IReadOnlyList<DashSpecDiagnostic> ValidateText(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions? parseOptions = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(specDirectory);
        parseOptions ??= DashSpecParseOptions.Editor;
        specDirectory = DashSpec.Modeling.Parse.Project.DashSpecProjectLocator.resolveProjectRoot(specDirectory);

        try
        {
            return ValidateByFileKind(text, filePath, specDirectory, parseOptions);
        }
        catch (DashSpecParseException ex)
        {
            return [TextPositions.ToDiagnostic(text, ex.Message, ex.SourceOffset)];
        }
        catch (DashSpec.Modeling.Core.DashSpecParseException ex)
        {
            return [TextPositions.ToDiagnostic(text, ex.Message, ex.SourceOffset)];
        }
        catch (FileNotFoundException ex)
        {
            return [MissingFileDiagnostic(text, ex)];
        }
        catch (DirectoryNotFoundException ex)
        {
            return [MissingFileDiagnostic(text, ex)];
        }
        catch (Exception ex)
        {
            return [new DashSpecDiagnostic(0, 0, 0, 1, ex.Message)];
        }
    }

    /// <summary>Missing asset: keep the loader's own message and point at the file name when the text mentions it.</summary>
    private static DashSpecDiagnostic MissingFileDiagnostic(string text, Exception ex)
    {
        var missingPath = ex is FileNotFoundException fnf && !string.IsNullOrWhiteSpace(fnf.FileName)
            ? fnf.FileName
            : null;

        int? offset = null;
        if (!string.IsNullOrWhiteSpace(missingPath))
        {
            var name = Path.GetFileName(missingPath.TrimEnd('"', '\''));
            if (!string.IsNullOrWhiteSpace(name))
            {
                var idx = text.IndexOf(name, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    offset = idx;
                }
            }
        }

        return TextPositions.ToDiagnostic(text, ex.Message, offset);
    }

    public delegate IReadOnlyList<DashSpecDiagnostic> UnitValidatorContributor(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions parseOptions);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, UnitValidatorContributor> UnitValidators =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["types"] = ValidateTypesUnit,
            ["flow"] = ValidateFlowUnit,
            ["catalog"] = LintCatalog,
            ["dashboard"] = ValidateAssembledRoot,
            ["section"] = ValidateSectionAssembled,
        };

    public static void RegisterUnitValidator(string unitKind, UnitValidatorContributor validator)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(unitKind);
        ArgumentNullException.ThrowIfNull(validator);
        UnitValidators[unitKind.Trim()] = validator;
    }

    private static IReadOnlyList<DashSpecDiagnostic> CollectSurfaceRuleDiagnostics(string text)
    {
        var tree = DashSpec.Modeling.Parse.Syntax.DashSpecSurfaceSyntax.parse(text);
        var findings = DashSpec.Modeling.Parse.Syntax.DashSpecRuleChecks.evaluateAll(tree.Root);
        if (findings.Length == 0)
        {
            return [];
        }

        var result = new List<DashSpecDiagnostic>(findings.Length);
        foreach (var finding in findings)
        {
            var diag = TextPositions.ToDiagnostic(text, finding.Message, finding.Span.Start);
            var sev = finding.Severity == DashSpec.Modeling.Core.DashSpecDiagnosticSeverity.Warning
                ? DashSpecDiagnosticSeverity.Warning
                : finding.Severity == DashSpec.Modeling.Core.DashSpecDiagnosticSeverity.Information
                    ? DashSpecDiagnosticSeverity.Information
                    : DashSpecDiagnosticSeverity.Error;
            result.Add(diag with { Severity = sev });
        }

        return result;
    }

    private static IReadOnlyList<DashSpecDiagnostic> ValidateTypesUnit(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions parseOptions)
    {
        var surfaceDiags = CollectSurfaceRuleDiagnostics(text);
        if (surfaceDiags.Any(d => d.Severity == DashSpecDiagnosticSeverity.Error))
        {
            return surfaceDiags;
        }

        _ = DashSpec.Modeling.Parse.Types.TypeProjector.parseTypesModule(text);
        return surfaceDiags;
    }

    private static IReadOnlyList<DashSpecDiagnostic> ValidateFlowUnit(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions parseOptions)
    {
        var surfaceDiags = CollectSurfaceRuleDiagnostics(text);
        if (surfaceDiags.Any(d => d.Severity == DashSpecDiagnosticSeverity.Error))
        {
            return surfaceDiags;
        }

        var corpus = DashSpecCompilerServicesHost.GetCorpus(specDirectory);
        var typeCatalog = corpus.GetTypeCatalog();
        var flowModule = DashSpec.Modeling.Parse.DataFlow.DataFlowProjector.parseModuleWithDefaults(
            text,
            typeCatalog,
            Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.DataFlow.DataFlowProviderBinding>.Some(
                DashSpec.Modeling.Parse.DataFlow.DataFlowProviderBinding.Infer),
            "utc");

        if (flowModule.Diagnostics.Length == 0)
        {
            return surfaceDiags;
        }

        var result = new List<DashSpecDiagnostic>(surfaceDiags);
        foreach (var flowDiag in flowModule.Diagnostics)
        {
            int? offset = null;
            if (Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Core.FlowEdge>.get_IsSome(flowDiag.Edge))
            {
                var edge = flowDiag.Edge.Value;
                var idx = text.IndexOf(DashSpec.Modeling.Core.FlowNodeIdModule.value(edge.To.NodeId), StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    offset = idx;
                }
            }

            result.Add(TextPositions.ToDiagnostic(text, $"[{flowDiag.Code}] {flowDiag.Message}", offset));
        }

        return result;
    }

    /// <summary>
    /// A `.ds` file is routed by the kind in its module header through the extensible
    /// <see cref="UnitValidators"/> contributor table or the unified <see cref="DashSpec.Modeling.Parse.UnitProjector"/>.
    /// </summary>
    private static IReadOnlyList<DashSpecDiagnostic> ValidateByFileKind(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions parseOptions)
    {
        if (!Path.GetExtension(filePath).Equals(".ds", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                new DashSpecDiagnostic(0, 0, 0, 1,
                    $"'{Path.GetFileName(filePath)}' is not a .ds unit — legacy document formats are retired."),
            ];
        }

        DashSpec.Modeling.Parse.Document.UnitImport.ensureBuiltinUnitsRegistered();
        var (unitKind, _) = FsharpDocument.UnitSource.tryKindAndId(text);

        if (!string.IsNullOrWhiteSpace(unitKind))
        {
            var trimmedKind = unitKind.Trim();
            if (UnitValidators.TryGetValue(trimmedKind, out var validator))
            {
                return validator(text, filePath, specDirectory, parseOptions);
            }

            if (Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.UnitPluginDescriptor>.get_IsSome(
                    DashSpec.Modeling.Parse.UnitProjector.tryResolve(trimmedKind)))
            {
                var surfaceDiags = CollectSurfaceRuleDiagnostics(text);
                if (surfaceDiags.Any(d => d.Severity == DashSpecDiagnosticSeverity.Error))
                {
                    return surfaceDiags;
                }

                var specDirOpt = string.IsNullOrWhiteSpace(specDirectory)
                    ? Microsoft.FSharp.Core.FSharpOption<string>.None
                    : Microsoft.FSharp.Core.FSharpOption<string>.Some(specDirectory);
                _ = DashSpec.Modeling.Parse.UnitProjector.project(text, specDirOpt);
                return surfaceDiags;
            }
        }

        return
        [
            new DashSpecDiagnostic(0, 0, 0, 1, string.IsNullOrWhiteSpace(unitKind)
                ? "No module header — a .ds unit starts with 'module <kind> <id>'."
                : $"Unknown module kind '{unitKind}'."),
        ];
    }

    /// <summary>
    /// A root (dashboard) is validated the way the runtime assembles it: section modules merged in,
    /// then the graph validation over the assembled document. The saved state rides the
    /// assembled-corpus cache; unsaved edits ride the request text (sections read from disk).
    /// </summary>
    private static IReadOnlyList<DashSpecDiagnostic> ValidateAssembledRoot(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions parseOptions)
    {
        var corpus = DashSpecCompilerServicesHost.GetCorpus(specDirectory);

        if (corpus.TryGetMemberText(filePath, out var diskText)
            && string.Equals(text, diskText, StringComparison.Ordinal))
        {
            // Saved state: the cached assembled root (one compile per corpus revision).
            if (!corpus.TryGetAssembledRoot(filePath, out var document, out var error, out var errorOffset))
                return [TextPositions.ToDiagnostic(text, error, errorOffset)];

            return GraphDiagnostics(document);
        }

        // Unsaved edits in this buffer: assemble from the request text, merge included.
        try
        {
            var document = DashSpecParser.Parse(text, specDirectory, corpus.AssembledOptions);
            return GraphDiagnostics(document);
        }
        catch (Exception ex) when (ex is not DashSpecParseException)
        {
            return [new DashSpecDiagnostic(0, 0, 0, 1, ex.Message)];
        }
    }

    /// <summary>
    /// A section is validated the way the runtime runs it: assembled by each importing root.
    /// The section's slice of the assembled graph validation is attributed through the graph's own
    /// edges — the section entry (ModulePath) and its card ids. An orphan section (no importing root)
    /// keeps the standalone composition as the fallback, plus a dead-code warning.
    /// </summary>
    private static IReadOnlyList<DashSpecDiagnostic> ValidateSectionAssembled(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions parseOptions)
    {
        var sectionNamespace = DashSpecCompilerServicesHost.OptionValue(FsharpDocument.UnitSource.namespaceOf(text));
        if (string.IsNullOrWhiteSpace(sectionNamespace))
        {
            // No namespace: nobody can import it — standalone composition.
            return ValidateStandalone(text, filePath, specDirectory, parseOptions);
        }

        var corpus = DashSpecCompilerServicesHost.GetCorpus(specDirectory);

        // Unsaved edits: the assembled view applies to the saved state; the live text
        // keeps the standalone feedback until flushed.
        if (!corpus.TryGetMemberText(filePath, out var diskText)
            || !string.Equals(text, diskText, StringComparison.Ordinal))
        {
            return ValidateStandalone(text, filePath, specDirectory, parseOptions);
        }

        var roots = corpus.ImportingRoots(sectionNamespace);
        if (roots.Count == 0)
        {
            var diagnostics = ValidateStandalone(text, filePath, specDirectory, parseOptions).ToList();
            diagnostics.Add(new DashSpecDiagnostic(
                0, 0, 0, 1,
                $"Section is not imported by any root — standalone validation only. Import it: import sections from {sectionNamespace} in a dashboard.",
                DashSpecDiagnosticSeverity.Warning));
            return diagnostics;
        }

        var sectionPath = Path.GetFullPath(filePath);
        var result = new List<DashSpecDiagnostic>();
        var assembledByAnyRoot = false;

        foreach (var root in roots)
        {
            if (!corpus.TryGetAssembledRoot(root, out var document, out var rootError, out _))
            {
                // The root fails to assemble — the message names the module it concerns.
                result.Add(new DashSpecDiagnostic(0, 0, 0, 1, $"{Path.GetFileName(root)}: {rootError}"));
                continue;
            }

            // The graph's section→file edge: does this root assemble our file?
            var sectionEntry = document.Sections.FirstOrDefault(section =>
            {
                var modulePath = DashSpecCompilerServicesHost.OptionValue(section.ModulePath);
                return modulePath is not null
                    && string.Equals(
                        Path.GetFullPath(modulePath.Trim()),
                        sectionPath,
                        StringComparison.OrdinalIgnoreCase);
            });
            if (sectionEntry is null)
            {
                // Imports the namespace but resolved to another file (shadow) — not us.
                continue;
            }

            assembledByAnyRoot = true;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { sectionEntry.Id };
            foreach (var cardId in sectionEntry.CardIds)
            {
                ids.Add(cardId);
            }

            foreach (var message in DashboardValidationCollector.Collect(document))
            {
                if (MentionsId(message, ids))
                {
                    result.Add(new DashSpecDiagnostic(0, 0, 0, 1, message));
                }
            }

            var sectionFindings = ResolutionLint.Analyze(document)
                .Where(finding => MentionsId(finding.FormatMessage(), ids))
                .ToArray();
            result.AddRange(ToDiagnostics(sectionFindings));
        }

        if (!assembledByAnyRoot && result.Count == 0)
        {
            // Shadowed everywhere — nobody assembled us; standalone as fallback.
            return ValidateStandalone(text, filePath, specDirectory, parseOptions);
        }

        return result;
    }

    /// <summary>Graph validation over an assembled document: the analyzer chain + resolution lint.</summary>
    private static IReadOnlyList<DashSpecDiagnostic> GraphDiagnostics(FsharpDocument.DashboardDocument document)
    {
        var diagnostics = new List<DashSpecDiagnostic>();
        foreach (var message in DashboardValidationCollector.Collect(document))
        {
            diagnostics.Add(new DashSpecDiagnostic(0, 0, 0, 1, message));
        }

        diagnostics.AddRange(ToDiagnostics(ResolutionLint.Analyze(document)));
        return diagnostics;
    }

    /// <summary>
    /// Standalone composition as the fallback view (orphan sections, unsaved live text, no
    /// namespace). Self-contained: the standalone parse failures return as diagnostics,
    /// not exceptions — callers may append their own notes to the result.
    /// </summary>
    private static IReadOnlyList<DashSpecDiagnostic> ValidateStandalone(
        string text,
        string filePath,
        string specDirectory,
        DashSpecParseOptions parseOptions)
    {
        try
        {
            var document = DashSpecParser.Parse(text, specDirectory, parseOptions);
            return ToDiagnostics(ResolutionLint.Analyze(document));
        }
        catch (DashSpecParseException ex)
        {
            return [TextPositions.ToDiagnostic(text, ex.Message, ex.SourceOffset)];
        }
        catch (DashSpec.Modeling.Core.DashSpecParseException ex)
        {
            return [TextPositions.ToDiagnostic(text, ex.Message, ex.SourceOffset)];
        }
        catch (FileNotFoundException ex)
        {
            return [MissingFileDiagnostic(text, ex)];
        }
        catch (DirectoryNotFoundException ex)
        {
            return [MissingFileDiagnostic(text, ex)];
        }
        catch (Exception ex)
        {
            return [new DashSpecDiagnostic(0, 0, 0, 1, ex.Message)];
        }
    }

    /// <summary>Messages quote ids in single quotes ('users', 'app_users') — quoted match avoids prefix hits.</summary>
    private static bool MentionsId(string message, IReadOnlySet<string> ids) =>
        ids.Any(id => message.Contains($"'{id}'", StringComparison.Ordinal));

    private static IReadOnlyList<DashSpecDiagnostic> LintCatalog(
        string text,
        string catalogPath,
        string specDirectory,
        DashSpecParseOptions parseOptions)
    {
        var catalog = CatalogReader.Parse(text);
        var result = new List<DashSpecDiagnostic>();
        foreach (var entry in catalog.Entries)
        {
            var specPath = CatalogReader.ResolveEntrySpecPath(catalogPath, entry.DashspecPath);
            var specDirectoryForEntry = Path.GetDirectoryName(specPath)!;
            var specText = File.ReadAllText(specPath);
            var (unitKind, _) = FsharpDocument.UnitSource.tryKindAndId(specText);

            if (!string.Equals(unitKind, "dashboard", StringComparison.OrdinalIgnoreCase))
            {
                // Non-dashboard entries (sections, legacy documents): full per-file kind
                // routing — sections validate assembled by their importing roots.
                result.AddRange(ValidateText(specText, specPath, specDirectoryForEntry, parseOptions));
                continue;
            }

            // Dashboard entries validate the way the runtime assembles them: imports merged,
            // root filters visible to section cards. The naive standalone parse used to fire
            // false "bind references unknown filter" errors on cards imported from sections.
            var corpus = DashSpecCompilerServicesHost.GetCorpus(specDirectoryForEntry);
            if (corpus.TryGetMemberText(specPath, out var diskText)
                && string.Equals(specText, diskText, StringComparison.Ordinal))
            {
                if (!corpus.TryGetAssembledRoot(specPath, out var assembled, out var error, out _))
                {
                    result.Add(new DashSpecDiagnostic(0, 0, 0, 1, $"{Path.GetFileName(specPath)}: {error}"));
                    continue;
                }

                AddAssembledCatalogFindings(result, assembled, entry);
            }
            else
            {
                try
                {
                    var assembled = DashSpecParser.Parse(specText, specDirectoryForEntry, corpus.AssembledOptions);
                    AddAssembledCatalogFindings(result, assembled, entry);
                }
                catch (DashSpecParseException ex)
                {
                    result.Add(TextPositions.ToDiagnostic(specText, ex.Message, ex.SourceOffset));
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    result.Add(MissingFileDiagnostic(specText, ex));
                }
                catch (Exception ex)
                {
                    result.Add(new DashSpecDiagnostic(0, 0, 0, 1, ex.Message));
                }
            }
        }

        return result;
    }

    /// <summary>Graph validation + entry-context resolution lint over an assembled root.</summary>
    private static void AddAssembledCatalogFindings(
        List<DashSpecDiagnostic> result,
        FsharpDocument.DashboardDocument document,
        CatalogEntryDefinition entry)
    {
        foreach (var message in DashboardValidationCollector.Collect(document))
        {
            result.Add(new DashSpecDiagnostic(0, 0, 0, 1, message));
        }

        result.AddRange(ToDiagnostics(ResolutionLint.Analyze(document, entry)));
    }

    private static IReadOnlyList<DashSpecDiagnostic> ToDiagnostics(IReadOnlyList<ResolutionLintFinding> findings)
    {
        if (findings.Count == 0)
        {
            return [];
        }

        return findings
            .Select(finding => new DashSpecDiagnostic(
                0,
                0,
                0,
                1,
                finding.FormatMessage(),
                finding.Severity == ResolutionLintSeverity.Information
                    ? DashSpecDiagnosticSeverity.Information
                    : DashSpecDiagnosticSeverity.Warning))
            .ToList();
    }
}
