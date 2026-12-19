using System.Collections.Concurrent;
using System.Text;
using AIGuiders.Platform.Modeling.Paths;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse;
using DashSpec.Modeling.Parse.Document;
using DashSpec.Modeling.Parse.Syntax;
using DashSpec.Modeling.Parse.Texts;
using Microsoft.FSharp.Core;

namespace DashSpec.Execution.Compilation;

/// <summary>
/// Self-documenting language &amp; workspace documentation generator (language/syntax/doc-comments-and-self-documenting-language).
/// Builds structured documentation catalogs and Markdown reference books directly from
/// <c>///</c> doc comments, <c>DashSpecGrammarGraph</c> grammar projections, and <c>module texts</c>
/// localization tables across <c>stdlib</c> and user <c>.ds</c> workspaces.
/// </summary>
public static class DashSpecDocGenerator
{
    private static readonly ConcurrentDictionary<string, DashSpecDocCatalog> StdlibCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, DashSpecCompiledBook> BookCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, DashSpec.Modeling.Parse.Import.ModuleImportState> StdlibTextStateCache = new(StringComparer.OrdinalIgnoreCase);

    public static DashSpecDocCatalog BuildStdlibCatalog(string? language = null)
    {
        var lang = NormalizeLanguage(language);
        if (StdlibCache.TryGetValue(lang, out var cached))
        {
            return cached;
        }

        DashSpec.Execution.Parsing.DashSpecParser.EnsureStdlibRegistered();
        UnitImport.ensureBuiltinUnitsRegistered();
        var state = CreateStdlibTextState(lang);
        FSharpFunc<string, FSharpOption<string>> resolver = FuncConvert.FromFunc<string, FSharpOption<string>>(
            state.TryResolveRawText);

        var allExtracted = new List<DashSpecSymbolDoc>();
        foreach (var resName in UnitSource.embeddedUnitPaths().OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
        {
            if (!resName.StartsWith("stdlib/", StringComparison.OrdinalIgnoreCase) ||
                !resName.EndsWith(".ds", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var textOpt = UnitSource.tryReadRaw(resName);
            if (FSharpOption<string>.get_IsNone(textOpt))
            {
                continue;
            }

            allExtracted.AddRange(DashSpecDocumentationExtractor.extractFromText(
                FSharpOption<string>.Some(resName),
                resolver,
                textOpt.Value));
        }

        var index = DashSpecDocumentationExtractor.indexBySymbol(allExtracted);
        var manualTitle = TryReadStdlibManualTitle();
        var catalog = BuildCatalogFromIndex(
            !string.IsNullOrWhiteSpace(manualTitle) ? manualTitle : "stdlib",
            lang,
            index,
            onlyRootModules: false);
        StdlibCache[lang] = catalog;
        return catalog;
    }

    private static DashSpecDocCatalog BuildCatalogFromIndex(
        string title,
        string lang,
        IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> index,
        bool onlyRootModules)
    {
        var nodes = index.Values
            .Where(d => FSharpOption<LanguageObjectKind>.get_IsSome(d.ObjectKind) &&
                        (!onlyRootModules || d.ObjectKind.Value.IsModule || d.ObjectKind.Value.IsReport || d.ObjectKind.Value.IsSection))
            .DistinctBy(d => d.Target);

        var sections = nodes
            .GroupBy(d => d.Kind, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DashSpecDocSection(g.Key, g.Key, g.ToList()))
            .ToList();

        return new DashSpecDocCatalog(title, lang, sections, index);
    }

    public static DashSpecDocCatalog BuildWorkspaceCatalog(string workspaceDir, string? language = null)
    {
        UnitImport.ensureBuiltinUnitsRegistered();
        var lang = NormalizeLanguage(language);
        var state = CreateStdlibTextState(lang);
        const string workspaceBaseTitle = "workspace";

        if (string.IsNullOrWhiteSpace(workspaceDir) || !Directory.Exists(workspaceDir))
        {
            return new DashSpecDocCatalog(
                workspaceBaseTitle,
                lang,
                [],
                new Dictionary<LanguageObjectRef, DashSpecSymbolDoc>());
        }

        var fullRoot = Path.GetFullPath(workspaceDir);
        var files = UnitIndexModule.corpusFiles(fullRoot)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var parsedUnits = new List<(string FilePath, string RawText, ParseTree Tree, FSharpOption<DashSpec.Modeling.Parse.UnitGrammar.UnitEnvelope> Envelope)>();
        foreach (var file in files)
        {
            try
            {
                var rawOpt = UnitSource.tryReadRaw(file);
                if (FSharpOption<string>.get_IsNone(rawOpt))
                {
                    continue;
                }

                var raw = rawOpt.Value;
                var tree = SyntaxTree.parse(raw);
                var envOpt = DashSpec.Modeling.Parse.UnitGrammar.tryUnwrapAny(tree.Root);
                parsedUnits.Add((file, raw, tree, envOpt));

                if (FSharpOption<DashSpec.Modeling.Parse.UnitGrammar.UnitEnvelope>.get_IsSome(envOpt) &&
                    envOpt.Value.Kind.IsTexts)
                {
                    var (_, _, payload) = DashSpec.Modeling.Parse.UnitProjector.project(raw, FSharpOption<string>.Some(fullRoot));
                    var doc = (TextsDocument)payload;
                    var docLang = FSharpOption<string>.get_IsSome(doc.Language) ? doc.Language.Value : "";
                    if (string.IsNullOrWhiteSpace(docLang) ||
                        LanguageMatches(docLang, lang))
                    {
                        state.RegisterTexts(doc);
                    }
                }
            }
            catch
            {
                // Ignore incomplete draft files during doc scan
            }
        }

        FSharpFunc<string, FSharpOption<string>> resolver = FuncConvert.FromFunc<string, FSharpOption<string>>(
            state.TryResolveRawText);

        var allExtracted = new List<DashSpecSymbolDoc>();
        foreach (var (file, _, tree, _) in parsedUnits)
        {
            try
            {
                var relPath = LogicalPath.Create(Path.GetRelativePath(fullRoot, file)).Value;
                allExtracted.AddRange(DashSpecDocumentationExtractor.extractFromTree(
                    FSharpOption<string>.Some(relPath),
                    resolver,
                    tree));
            }
            catch
            {
                // Ignore unparseable file
            }
        }

        var index = DashSpecDocumentationExtractor.indexBySymbol(allExtracted);
        return BuildCatalogFromIndex(
            $"{workspaceBaseTitle} ({Path.GetFileName(fullRoot)})",
            lang,
            index,
            onlyRootModules: true);
    }

    public static DashSpecDocCatalog BuildWorkspaceCatalogFromResolvedDocs(
        IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> resolvedDocs,
        string? language = null)
    {
        var lang = NormalizeLanguage(language);
        const string workspaceBaseTitle = "workspace";

        if (resolvedDocs is null || resolvedDocs.Count == 0)
        {
            return new DashSpecDocCatalog(
                workspaceBaseTitle,
                lang,
                [],
                new Dictionary<LanguageObjectRef, DashSpecSymbolDoc>());
        }

        return BuildCatalogFromIndex(workspaceBaseTitle, lang, resolvedDocs, onlyRootModules: true);
    }

    public static DashSpecCompiledBook BuildDocumentationBook(
        DashboardDocument? activeDocument,
        string? workspaceDir = null,
        string? language = null)
    {
        var lang = NormalizeLanguage(language);
        var docId = activeDocument?.Id ?? "";
        var docCount = activeDocument?.ResolvedDocumentation.Count ?? 0;
        var normDir = string.IsNullOrWhiteSpace(workspaceDir) ? "" : Path.GetFullPath(workspaceDir);
        var cacheKey = $"{lang}::{docId}::{docCount}::{normDir}";
        if (BookCache.TryGetValue(cacheKey, out var cachedBook))
        {
            return cachedBook;
        }

        var stdlib = BuildStdlibCatalog(lang);
        var workspace = docCount > 0
            ? BuildWorkspaceCatalogFromResolvedDocs(activeDocument!.ResolvedDocumentation, lang)
            : BuildWorkspaceCatalog(normDir, lang);

        return CompileDocumentationBookCore(stdlib, workspace, normDir, lang, cacheKey);
    }

    public static DashSpecCompiledBook BuildDocumentationBook(string? workspaceDir = null, string? language = null)
    {
        var lang = NormalizeLanguage(language);
        var normDir = string.IsNullOrWhiteSpace(workspaceDir) ? "" : Path.GetFullPath(workspaceDir);
        var cacheKey = $"{lang}::{normDir}";
        if (BookCache.TryGetValue(cacheKey, out var cachedBook))
        {
            return cachedBook;
        }

        var stdlib = BuildStdlibCatalog(lang);
        var workspace = BuildWorkspaceCatalog(normDir, lang);

        return CompileDocumentationBookCore(stdlib, workspace, normDir, lang, cacheKey);
    }

    private static DashSpecCompiledBook CompileDocumentationBookCore(
        DashSpecDocCatalog stdlib,
        DashSpecDocCatalog workspace,
        string? workspaceDir,
        string lang,
        string cacheKey)
    {
        var globalIndex = new Dictionary<LanguageObjectRef, DashSpecSymbolDoc>();
        foreach (var kv in stdlib.SymbolIndex)
        {
            globalIndex[kv.Key] = kv.Value;
        }
        foreach (var kv in workspace.SymbolIndex)
        {
            globalIndex[kv.Key] = kv.Value;
        }

        string? docModuleText = null;
        if (!string.IsNullOrWhiteSpace(workspaceDir) && Directory.Exists(workspaceDir))
        {
            foreach (var file in UnitIndexModule.corpusFiles(Path.GetFullPath(workspaceDir)))
            {
                var rawOpt = UnitSource.tryReadRaw(file);
                if (FSharpOption<string>.get_IsSome(rawOpt))
                {
                    var (kind, _) = UnitSource.tryKindAndId(rawOpt.Value);
                    if (string.Equals(kind, "documentation", StringComparison.OrdinalIgnoreCase))
                    {
                        docModuleText = rawOpt.Value;
                        break;
                    }
                }
            }
        }

        if (string.IsNullOrWhiteSpace(docModuleText))
        {
            var manualOpt = UnitSource.tryReadRaw("stdlib/documentation/dashspec_manual.ds");
            if (FSharpOption<string>.get_IsSome(manualOpt))
            {
                docModuleText = manualOpt.Value;
            }
        }

        if (string.IsNullOrWhiteSpace(docModuleText))
        {
            var fallbackTpl = ResolveDocTemplate("doxygen_doc", workspaceDir);
            var (fallbackSlots, fallbackCss) = fallbackTpl.ResolveDocShellColumns();
            return new DashSpecCompiledBook(
                "dashspec_manual",
                stdlib.Title,
                "",
                "",
                lang,
                fallbackTpl,
                fallbackSlots,
                fallbackCss,
                [],
                globalIndex);
        }

        var (_, _, projectedObj) = DashSpec.Modeling.Parse.UnitProjector.project(
            docModuleText,
            string.IsNullOrWhiteSpace(workspaceDir) ? FSharpOption<string>.None : FSharpOption<string>.Some(workspaceDir));
        var parsed = (DocumentationModuleDocument)projectedObj;
        var templateId = FSharpOption<string>.get_IsSome(parsed.TemplateId) && !string.IsNullOrWhiteSpace(parsed.TemplateId.Value)
            ? parsed.TemplateId.Value.Trim()
            : "doxygen_doc";
        var resolvedTemplate = ResolveDocTemplate(templateId, workspaceDir);
        var (shellSlots, shellCss) = resolvedTemplate.ResolveDocShellColumns();

        var state = CreateStdlibTextState(lang);
        var compiledPages = parsed.Pages
            .Select(p => CompileBookPage(p, stdlib, workspace, state))
            .ToList();

        var compiledBook = new DashSpecCompiledBook(
            parsed.Id,
            parsed.Title,
            parsed.Markdown,
            DocMarkupBridge.compile(parsed.Markdown),
            lang,
            resolvedTemplate,
            shellSlots,
            shellCss,
            compiledPages,
            globalIndex);
        BookCache[cacheKey] = compiledBook;
        return compiledBook;
    }

    private static TemplateDocument ProjectTemplate(string text, string? workspaceDir = null)
    {
        var dirOpt = string.IsNullOrWhiteSpace(workspaceDir)
            ? FSharpOption<string>.None
            : FSharpOption<string>.Some(workspaceDir);
        var (_, _, payload) = DashSpec.Modeling.Parse.UnitProjector.project(text, dirOpt);
        return (TemplateDocument)payload;
    }

    private static TemplateDocument ResolveDocTemplate(string templateId, string? workspaceDir)
    {
        if (!string.IsNullOrWhiteSpace(workspaceDir) && Directory.Exists(workspaceDir))
        {
            var idx = UnitIndexModule.build(Path.GetFullPath(workspaceDir));
            var entryOpt = idx.TryFindUnit("template", templateId);
            if (FSharpOption<UnitIndexEntry>.get_IsSome(entryOpt))
            {
                var rawOpt = UnitSource.tryReadRaw(entryOpt.Value.Path);
                if (FSharpOption<string>.get_IsSome(rawOpt))
                {
                    try
                    {
                        return ProjectTemplate(rawOpt.Value, workspaceDir);
                    }
                    catch
                    {
                        // Fall back to stdlib template
                    }
                }
            }
        }

        foreach (var candidate in new[] { $"stdlib/templates/{templateId}.ds", "stdlib/templates/doxygen_doc.ds" })
        {
            var rawOpt = UnitSource.tryReadRaw(candidate);
            if (FSharpOption<string>.get_IsSome(rawOpt))
            {
                try
                {
                    return ProjectTemplate(rawOpt.Value);
                }
                catch
                {
                    // Fall back
                }
            }
        }

        return ProjectTemplate(
            "module template doxygen_doc\nkind = doc\n[ tree:2 article:7 toc:2 ]\nend template");
    }

    private static DashSpecCompiledBookPage CompileBookPage(
        DocumentationPageDefinition page,
        DashSpecDocCatalog stdlib,
        DashSpecDocCatalog workspace,
        DashSpec.Modeling.Parse.Import.ModuleImportState state)
    {
        var scopeOpt = FSharpOption<DocumentationSymbolScope>.get_IsSome(page.SymbolScope)
            ? page.SymbolScope.Value
            : null;
        var scopeId = scopeOpt is not null
            ? DocumentationSymbolScopeModule.toScopeId(scopeOpt)
            : null;
        var reportUnit = FSharpOption<string>.get_IsSome(page.EmbeddedReportUnit)
            ? page.EmbeddedReportUnit.Value.Trim()
            : null;

        IReadOnlyList<DashSpecDocSection> rawSections = scopeOpt switch
        {
            { IsWorkspace: true } => workspace.Sections,
            { IsAll: true } => stdlib.Sections.Concat(workspace.Sections).ToList(),
            { IsStdlib: true } => stdlib.Sections,
            _ => [],
        };

        var filteredSections = FilterAndGroupSections(page, rawSections, state);

        var subSections = page.Sections
            .Select(s => CompileBookPage(s, stdlib, workspace, state))
            .ToList();

        return new DashSpecCompiledBookPage(
            page.Id,
            page.Title,
            page.Markdown,
            DocMarkupBridge.compile(page.Markdown),
            scopeId ?? "",
            reportUnit ?? "",
            subSections,
            filteredSections);
    }

    private static IReadOnlyList<DashSpecDocSection> FilterAndGroupSections(
        DocumentationPageDefinition page,
        IReadOnlyList<DashSpecDocSection> rawSections,
        DashSpec.Modeling.Parse.Import.ModuleImportState state)
    {
        if (rawSections.Count == 0)
        {
            return [];
        }

        var roleFilter = FSharpOption<string>.get_IsSome(page.RoleFilter) ? page.RoleFilter.Value : null;
        var localityFilter = FSharpOption<string>.get_IsSome(page.LocalityFilter) ? page.LocalityFilter.Value : null;
        var severityFilter = FSharpOption<string>.get_IsSome(page.SeverityFilter) ? page.SeverityFilter.Value : null;
        var allowedKinds = page.KindFilters ?? [];
        var nsFilter = FSharpOption<string>.get_IsSome(page.NamespaceFilter) ? page.NamespaceFilter.Value : null;
        var groupByOpt = FSharpOption<DocumentationGroupBy>.get_IsSome(page.GroupBy) ? page.GroupBy.Value : null;

        bool MatchesFilters(DashSpecSymbolDoc doc)
        {
            if (!string.IsNullOrWhiteSpace(roleFilter))
            {
                var role = TryGetSymbolTag(doc, "role");
                if (!string.Equals(role, roleFilter, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(localityFilter))
            {
                var loc = TryGetSymbolTag(doc, "locality");
                if (!string.Equals(loc, localityFilter, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(severityFilter))
            {
                var sev = TryGetSymbolTag(doc, "severity");
                if (!string.Equals(sev, severityFilter, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            if (allowedKinds.Length > 0)
            {
                var docKindOpt = doc.ObjectKind;
                if (FSharpOption<LanguageObjectKind>.get_IsNone(docKindOpt) ||
                    !allowedKinds.Contains(docKindOpt.Value))
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(nsFilter))
            {
                var ns = FSharpOption<string>.get_IsSome(doc.Namespace) ? doc.Namespace.Value : "";
                if (!string.Equals(ns, nsFilter, StringComparison.OrdinalIgnoreCase) &&
                    !ns.StartsWith(nsFilter + ".", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        if (groupByOpt is null || groupByOpt.IsNoGrouping)
        {
            var result = new List<DashSpecDocSection>();
            foreach (var sec in rawSections)
            {
                var matching = sec.Units.Where(MatchesFilters).ToList();
                if (matching.Count > 0)
                {
                    result.Add(new DashSpecDocSection(sec.CategoryId, sec.CategoryTitle, matching));
                }
            }
            return result;
        }

        var allMatching = rawSections
            .SelectMany(s => s.Units)
            .Where(MatchesFilters)
            .ToList();

        if (allMatching.Count == 0)
        {
            return [];
        }

        string GroupKey(DashSpecSymbolDoc doc) =>
            groupByOpt switch
            {
                { IsRole: true } => TryGetSymbolTag(doc, "role") ?? "other",
                { IsLocality: true } => TryGetSymbolTag(doc, "locality") ?? "other",
                { IsSeverity: true } => TryGetSymbolTag(doc, "severity") ?? "other",
                { IsKind: true } => doc.Kind,
                { IsNamespace: true } => FSharpOption<string>.get_IsSome(doc.Namespace) ? doc.Namespace.Value : "global",
                _ => "all",
            };

        bool SubSectionMatchesKey(DocumentationPageDefinition s, string key) =>
            groupByOpt switch
            {
                { IsRole: true } => FSharpOption<string>.get_IsSome(s.RoleFilter) &&
                                    string.Equals(s.RoleFilter.Value, key, StringComparison.OrdinalIgnoreCase),
                { IsLocality: true } => FSharpOption<string>.get_IsSome(s.LocalityFilter) &&
                                        string.Equals(s.LocalityFilter.Value, key, StringComparison.OrdinalIgnoreCase),
                { IsSeverity: true } => FSharpOption<string>.get_IsSome(s.SeverityFilter) &&
                                        string.Equals(s.SeverityFilter.Value, key, StringComparison.OrdinalIgnoreCase),
                { IsKind: true } => s.KindFilters is not null &&
                                    s.KindFilters.Any(k => string.Equals(LanguageObjectKindModule.toKeyword(k), key, StringComparison.OrdinalIgnoreCase) ||
                                                           string.Equals(LanguageObjectKindModule.toShortKeyword(k), key, StringComparison.OrdinalIgnoreCase)),
                _ => false,
            };

        int GroupOrder(string key)
        {
            var idx = Array.FindIndex(page.Sections, s => SubSectionMatchesKey(s, key));
            return idx >= 0 ? idx : int.MaxValue;
        }

        string GroupTitle(string key)
        {
            var matchedSubSection = page.Sections.FirstOrDefault(s => SubSectionMatchesKey(s, key));
            return matchedSubSection is not null && !string.IsNullOrWhiteSpace(matchedSubSection.Title)
                ? matchedSubSection.Title
                : key;
        }

        return allMatching
            .GroupBy(GroupKey, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => GroupOrder(g.Key))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DashSpecDocSection(
                g.Key,
                GroupTitle(g.Key),
                g.ToList()))
            .ToList();
    }

    public static string? TryGetSymbolTag(DashSpecSymbolDoc doc, string key)
    {
        var opt = DashSpecSymbolDocModule.tryGetTag(key, doc);
        return FSharpOption<string>.get_IsSome(opt) ? opt.Value : null;
    }

    public static string RenderMarkdown(DashSpecDocCatalog catalog)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {catalog.Title}");
        sb.AppendLine();

        foreach (var section in catalog.Sections)
        {
            if (section.Units.Count == 0)
            {
                continue;
            }

            sb.AppendLine($"## {section.CategoryTitle}");
            sb.AppendLine();

            foreach (var unit in section.Units)
            {
                var titleSuffix = FSharpOption<string>.get_IsSome(unit.Title) && !string.IsNullOrWhiteSpace(unit.Title.Value)
                    ? $" — {unit.Title.Value}"
                    : "";
                sb.AppendLine($"### `{unit.Signature}`{titleSuffix}");
                if (FSharpOption<string>.get_IsSome(unit.SourcePath))
                {
                    sb.AppendLine($"`{unit.SourcePath.Value}:{unit.Line}`");
                }
                sb.AppendLine();

                if (!string.IsNullOrWhiteSpace(unit.Markdown))
                {
                    sb.AppendLine(unit.Markdown);
                    sb.AppendLine();
                }

                if (unit.Children.Length > 0)
                {
                    RenderChildrenMarkdown(sb, unit.Children, depth: 0);
                    sb.AppendLine();
                }
            }
        }

        return sb.ToString().TrimEnd() + Environment.NewLine;
    }

    private static void RenderChildrenMarkdown(StringBuilder sb, DashSpecSymbolDoc[] children, int depth)
    {
        var indent = new string(' ', depth * 2);
        foreach (var child in children)
        {
            var titlePart = FSharpOption<string>.get_IsSome(child.Title) && !string.IsNullOrWhiteSpace(child.Title.Value)
                ? $" (*{child.Title.Value}*)"
                : "";
            var docPart = !string.IsNullOrWhiteSpace(child.Markdown)
                ? $" — {child.Markdown}"
                : "";
            sb.AppendLine($"{indent}- **`{child.Signature}`**{titlePart}{docPart}");
            if (child.Children.Length > 0)
            {
                RenderChildrenMarkdown(sb, child.Children, depth + 1);
            }
        }
    }

    private static DashSpec.Modeling.Parse.Import.ModuleImportState CreateStdlibTextState(string language)
    {
        if (StdlibTextStateCache.TryGetValue(language, out var cachedState))
        {
            return cachedState;
        }

        DashSpec.Execution.Parsing.DashSpecParser.EnsureStdlibRegistered();
        var state = new DashSpec.Modeling.Parse.Import.ModuleImportState();
        var textDocs = new List<TextsDocument>();

        foreach (var resName in UnitSource.embeddedUnitPaths().OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
        {
            if (!resName.StartsWith("stdlib/texts/", StringComparison.OrdinalIgnoreCase) ||
                !resName.EndsWith(".ds", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var textOpt = UnitSource.tryReadRaw(resName);
            if (FSharpOption<string>.get_IsNone(textOpt))
            {
                continue;
            }

            try
            {
                var (_, _, payload) = DashSpec.Modeling.Parse.UnitProjector.project(textOpt.Value, FSharpOption<string>.None);
                textDocs.Add((TextsDocument)payload);
            }
            catch
            {
                // Ignore parse issues
            }
        }

        foreach (var doc in textDocs.Where(d =>
                     !FSharpOption<string>.get_IsSome(d.Language) ||
                     !LanguageMatches(d.Language.Value, language)))
        {
            state.RegisterTexts(doc);
        }

        foreach (var doc in textDocs.Where(d =>
                     FSharpOption<string>.get_IsSome(d.Language) &&
                     LanguageMatches(d.Language.Value, language)))
        {
            state.RegisterTexts(doc);
        }

        StdlibTextStateCache[language] = state;
        return state;
    }

    private static bool LanguageMatches(string docLang, string requestedLang)
    {
        if (string.IsNullOrWhiteSpace(docLang) || string.IsNullOrWhiteSpace(requestedLang))
        {
            return false;
        }

        try
        {
            var dIso = System.Globalization.CultureInfo.GetCultureInfo(docLang.Trim()).TwoLetterISOLanguageName;
            var rIso = System.Globalization.CultureInfo.GetCultureInfo(requestedLang.Trim()).TwoLetterISOLanguageName;
            return string.Equals(dIso, rIso, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(docLang.Trim(), requestedLang.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string TryReadStdlibManualTitle()
    {
        var manualOpt = UnitSource.tryReadRaw("stdlib/documentation/dashspec_manual.ds");
        if (FSharpOption<string>.get_IsNone(manualOpt))
        {
            return "";
        }

        try
        {
            var (_, _, payload) = DashSpec.Modeling.Parse.UnitProjector.project(manualOpt.Value, FSharpOption<string>.None);
            return ((DocumentationModuleDocument)payload).Title;
        }
        catch
        {
            return "";
        }
    }

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? "ru-RU" : language.Trim();
}
