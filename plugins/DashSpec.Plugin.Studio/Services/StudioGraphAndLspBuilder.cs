#nullable enable

using System.Text.Json;
using System.Text.Json.Serialization;
using AIGuiders.Platform.Modeling.CodeCenter;
using AIGuiders.Platform.Modeling.Language;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;
using ModelingGraphs = AIGuiders.Platform.Modeling.Graphs;
using FlowNodeId = AIGuiders.Platform.Modeling.Core.Identity.Identity<DashSpec.Modeling.Core.FlowNodeEntity, DashSpec.Modeling.Core.SymbolName>;
using WiringNodeId = AIGuiders.Platform.Modeling.Core.Identity.Identity<DashSpec.Modeling.Core.WiringNodeEntity, DashSpec.Modeling.Core.SymbolName>;
using DashSpec.Execution.Compilation;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Language.Adapters.DashSpec;
using DashSpec.Modeling.Parse.Syntax;

namespace DashSpec.Plugin.Studio.Services;

public sealed record StudioLspDiagnosticDto(
    int StartLineNumber,
    int StartColumn,
    int EndLineNumber,
    int EndColumn,
    string Message,
    string Severity,
    string Code);

public sealed record StudioLspCompletionDto(
    string Label,
    string InsertText,
    string Kind,
    string? Detail);

public sealed record StudioLspDefinitionDto(
    string RelativePath,
    int LineNumber,
    int Column);

public sealed record StudioLspSymbolDto(
    string Name,
    string Kind,
    int StartLineNumber,
    int StartColumn,
    int EndLineNumber,
    int EndColumn);

public sealed record StudioReferenceItemDto(
    string SymbolName,
    string RelativePath,
    int LineNumber,
    int Column,
    int EndColumn,
    string LinePreview);

public sealed record StudioHoverDto(
    string Title,
    string Detail,
    string? DefinedInPath,
    int? DefinedAtLine);

/// <summary>
/// Builds Monaco LSP payloads (diagnostics markers, completions, definitions, references, symbols)
/// and Apache ECharts <c>type: "graph"</c> options directly from typed <see cref="WiringGraph"/> and <see cref="FlowGraph"/>.
/// </summary>
public static class StudioGraphAndLspBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static IReadOnlyList<StudioLspDiagnosticDto> BuildMonacoMarkers(StudioDocumentInspection inspection)
    {
        return inspection.FileDiagnostics
            .Select(d => new StudioLspDiagnosticDto(
                Math.Max(1, d.Span.Line),
                Math.Max(1, d.Span.Column),
                Math.Max(1, d.Span.EndLine),
                Math.Max(2, d.Span.EndColumn),
                d.Message,
                d.Severity == Severity.Error ? "error" : d.Severity == Severity.Warning ? "warning" : "info",
                d.Id))
            .ToList();
    }

    public static IReadOnlyList<StudioLspSymbolDto> BuildMonacoSymbols(string relativePath, string text)
    {
        try
        {
            return DashSpecSymbolIndex.collectDefinitions(relativePath, text)
                .Select(s => new StudioLspSymbolDto(
                    s.Name,
                    s.Kind,
                    Math.Max(1, s.Span.Line),
                    Math.Max(1, s.Span.Column),
                    Math.Max(1, s.Span.EndLine),
                    Math.Max(2, s.Span.EndColumn)))
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public static async Task<IReadOnlyList<StudioLspCompletionDto>> GetCompletionsAsync(
        StudioWorkspaceService workspace,
        string relativePath,
        string text,
        int lineNumber,
        int column,
        CancellationToken ct = default)
    {
        var root = workspace.ResolveWorkspaceRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var req = new LanguageRequest(fullPath, lineNumber, column, text, root, LanguageIds.Dashspec);
        var result = await workspace.LanguageBackend.GetCompletionsAsync(req, ct);
        return result.Items
            .Select(s => new StudioLspCompletionDto(s.Label, s.InsertText, s.Kind ?? "keyword", s.Detail))
            .ToList();
    }

    public static async Task<StudioLspDefinitionDto?> ResolveDefinitionAsync(
        StudioWorkspaceService workspace,
        string relativePath,
        string text,
        int lineNumber,
        int column,
        CancellationToken ct = default)
    {
        var root = workspace.ResolveWorkspaceRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var req = new LanguageRequest(fullPath, lineNumber, column, text, root, LanguageIds.Dashspec);
        var nav = await workspace.LanguageBackend.GoToDefinitionAsync(req, ct);
        if (nav is null || nav.Declarations is null || nav.Declarations.Length == 0 || string.IsNullOrWhiteSpace(nav.Definition.Path))
        {
            return null;
        }

        return new StudioLspDefinitionDto(
            workspace.ToRelativePath(nav.Definition.Path),
            Math.Max(1, nav.Definition.Line),
            Math.Max(1, nav.Definition.Column));
    }

    public static async Task<IReadOnlyList<StudioLspDefinitionDto>> FindReferencesAsync(
        StudioWorkspaceService workspace,
        string relativePath,
        string text,
        int lineNumber,
        int column,
        CancellationToken ct = default)
    {
        var root = workspace.ResolveWorkspaceRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var req = new LanguageRequest(fullPath, lineNumber, column, text, root, LanguageIds.Dashspec);
        var res = await workspace.LanguageBackend.FindUsagesAsync(req, ct);
        return res.References
            .Select(r => new StudioLspDefinitionDto(
                workspace.ToRelativePath(r.Span.Path),
                Math.Max(1, r.Span.Line),
                Math.Max(1, r.Span.Column)))
            .ToList();
    }

    public static async Task<IReadOnlyList<StudioReferenceItemDto>> FindRichReferencesAsync(
        StudioWorkspaceService workspace,
        string relativePath,
        string text,
        int lineNumber,
        int column,
        CancellationToken ct = default)
    {
        var root = workspace.ResolveWorkspaceRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var req = new LanguageRequest(fullPath, lineNumber, column, text, root, LanguageIds.Dashspec);
        var sym = await workspace.LanguageBackend.GetSymbolAtPositionAsync(req, ct);
        var symbolName = sym is not null && !string.IsNullOrWhiteSpace(sym.Name) ? sym.Name : "symbol";

        var res = await workspace.LanguageBackend.FindUsagesAsync(req, ct);
        if (res?.References is null)
        {
            return [];
        }
        return res.References
            .Select(r => new StudioReferenceItemDto(
                symbolName,
                workspace.ToRelativePath(r.Span.Path),
                Math.Max(1, r.Span.Line),
                Math.Max(1, r.Span.Column),
                Math.Max(2, r.Span.EndColumn),
                r.Kind))
            .ToList();
    }

    public static async Task<StudioHoverDto?> BuildHoverInfoAsync(
        StudioWorkspaceService workspace,
        string relativePath,
        string text,
        int lineNumber,
        int column,
        CancellationToken ct = default)
    {
        var root = workspace.ResolveWorkspaceRoot();
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var req = new LanguageRequest(fullPath, lineNumber, column, text, root, LanguageIds.Dashspec);
        var sym = await workspace.LanguageBackend.GetSymbolAtPositionAsync(req, ct);
        if (sym is null || string.IsNullOrWhiteSpace(sym.Name))
        {
            return null;
        }

        var nav = await workspace.LanguageBackend.GoToDefinitionAsync(req, ct);
        var defRel = nav is not null && nav.Declarations is { Length: > 0 } && !string.IsNullOrWhiteSpace(nav.Definition.Path)
            ? workspace.ToRelativePath(nav.Definition.Path)
            : relativePath;
        var defLine = nav is not null && nav.Declarations is { Length: > 0 } ? nav.Definition.Line : sym.Span.Line;

        DashSpecSymbolDoc? symbolDoc = null;
        var localDocs = DashSpecDocumentationExtractor.indexBySymbol(
            DashSpecDocumentationExtractor.extractFromText(
                Microsoft.FSharp.Core.FSharpOption<string>.Some(relativePath),
                Microsoft.FSharp.Core.FuncConvert.FromFunc<string, Microsoft.FSharp.Core.FSharpOption<string>>(_ => Microsoft.FSharp.Core.FSharpOption<string>.None),
                text));
        if (!localDocs.TryGetValue(sym.Name, out symbolDoc))
        {
            var wsCat = DashSpecDocGenerator.BuildWorkspaceCatalog(root);
            if (!wsCat.SymbolIndex.TryGetValue(sym.Name, out symbolDoc))
            {
                var stdlibCat = DashSpecDocGenerator.BuildStdlibCatalog();
                stdlibCat.SymbolIndex.TryGetValue(sym.Name, out symbolDoc);
            }
        }

        var title = symbolDoc is not null && !string.IsNullOrWhiteSpace(symbolDoc.Signature)
            ? symbolDoc.Signature
            : $"{sym.Kind} {sym.Name}";

        var detailSb = new System.Text.StringBuilder();
        if (symbolDoc is not null && !string.IsNullOrWhiteSpace(symbolDoc.Markdown))
        {
            detailSb.AppendLine(symbolDoc.Markdown);
            detailSb.AppendLine();
        }

        if (symbolDoc is { Children.Length: > 0 })
        {
            foreach (var child in symbolDoc.Children.Take(10))
            {
                var childDoc = !string.IsNullOrWhiteSpace(child.Markdown) ? $" — {child.Markdown}" : "";
                detailSb.AppendLine($"- `{child.Signature}`{childDoc}");
            }
            detailSb.AppendLine();
        }

        var sourceLabel = symbolDoc is not null && Microsoft.FSharp.Core.FSharpOption<string>.get_IsSome(symbolDoc.SourcePath)
            ? $"{symbolDoc.SourcePath.Value}:{symbolDoc.Line}"
            : $"{defRel}:{defLine}";
        detailSb.Append($"Определён в `{sourceLabel}`");

        return new StudioHoverDto(
            title,
            detailSb.ToString().Trim(),
            defRel,
            defLine);
    }

    /// <summary>
    /// Encodes <see cref="SyntaxTree.classifiedSpans"/> (<see cref="DashSpecSyntaxKind"/>) into Monaco's
    /// 5-integer relative SemanticTokens <c>data</c> array: <c>[deltaLine, deltaStartChar, length, tokenType, tokenModifiers]</c>.
    /// </summary>
    public static int[] BuildMonacoSemanticTokensData(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var tree = SyntaxTree.parse(text);
        var spans = SyntaxTree.classifiedSpans(tree);
        if (spans.Count == 0)
        {
            return [];
        }

        var lineStarts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                lineStarts.Add(i + 1);
            }
        }

        var startsArr = lineStarts.ToArray();
        var data = new List<int>(spans.Count * 5);
        var prevLine = 0;
        var prevChar = 0;

        foreach (var span in spans)
        {
            if (span.Start < 0 || span.Start >= text.Length || span.Length <= 0)
            {
                continue;
            }

            // Do not emit multi-line tokens as a single span in Monaco semantic tokens
            var endOffset = Math.Min(text.Length, span.Start + span.Length);
            var lineIdx = Array.BinarySearch(startsArr, span.Start);
            if (lineIdx < 0)
            {
                lineIdx = Math.Max(0, ~lineIdx - 1);
            }

            var lineStart = startsArr[lineIdx];
            var nextLineStart = lineIdx + 1 < startsArr.Length ? startsArr[lineIdx + 1] : text.Length;
            var singleLineLength = Math.Min(span.Length, Math.Max(1, nextLineStart - span.Start));
            var startChar = span.Start - lineStart;

            var deltaLine = lineIdx - prevLine;
            var deltaStart = deltaLine == 0 ? startChar - prevChar : startChar;
            if (deltaLine < 0 || deltaStart < 0)
            {
                continue;
            }

            var tokenTypeIndex = (int)span.Kind;
            data.Add(deltaLine);
            data.Add(deltaStart);
            data.Add(singleLineLength);
            data.Add(tokenTypeIndex);
            data.Add(0);

            prevLine = lineIdx;
            prevChar = startChar;
        }

        return data.ToArray();
    }

    /// <summary>
    /// Returns the list of graph node IDs available for symbol neighborhood filtering in the current document.
    /// </summary>
    public static IReadOnlyList<string> GetGraphNodeIds(StudioDocumentInspection? inspection)
    {
        if (inspection is null)
        {
            return [];
        }

        if (inspection.FlowGraph is { } flowGraph)
        {
            return flowGraph.Nodes.Keys
                .Select(FlowNodeIdModule.value)
                .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        if (inspection.WiringGraph is { } wiringGraph)
        {
            return wiringGraph.Nodes.Keys
                .Select(WiringNodeIdModule.value)
                .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return [];
    }

    /// <summary>
    /// Converts a typed <see cref="WiringGraph"/> or <see cref="FlowGraph"/> into an Apache ECharts <c>type: "graph"</c> JSON option.
    /// When <paramref name="focusSymbol"/> is provided, builds the ego-network (1..2 hop neighborhood) around that symbol.
    /// </summary>
    public static string BuildEChartsGraphOptionJson(StudioDocumentInspection inspection, string? focusSymbol = null)
    {
        if (inspection.FlowGraph is { } flowGraph)
        {
            var sliced = string.IsNullOrWhiteSpace(focusSymbol)
                ? flowGraph
                : FlowGraphModule.sliceNeighborhood(focusSymbol, 2, flowGraph);
            return BuildFlowGraphOption(sliced, focusSymbol);
        }

        if (inspection.WiringGraph is { } wiringGraph)
        {
            var sliced = string.IsNullOrWhiteSpace(focusSymbol)
                ? wiringGraph
                : WiringGraphModule.sliceNeighborhood(focusSymbol, 1, wiringGraph);
            return BuildWiringGraphOption(sliced, focusSymbol);
        }

        return BuildConceptAstGraphOption(inspection);
    }

    private static Dictionary<TId, int> ComputeLongestDagLayers<TId, TNode, TEdge>(
        IEnumerable<TId> vertices,
        ModelingGraphs.Graph<TId, TNode, TEdge> dag,
        Func<TId, string> formatId,
        Func<TId, int>? priority = null)
        where TId : notnull
    {
        var vertexSet = new HashSet<TId>(vertices);
        var layers = new Dictionary<TId, int>();
        if (vertexSet.Count == 0)
        {
            return layers;
        }

        var induced = ModelingGraphs.Graph.induce(SetModule.OfSeq(vertexSet), dag);
        var topo = ModelingGraphs.GraphTraversal.topologicalSort(induced);
        if (topo.IsOk)
        {
            foreach (var v in vertexSet)
            {
                layers[v] = 0;
            }

            foreach (var u in topo.ResultValue)
            {
                if (!vertexSet.Contains(u))
                {
                    continue;
                }

                var uLayer = layers[u];
                foreach (var b in ModelingGraphs.Graph.outBindings(u, induced))
                {
                    if (vertexSet.Contains(b.To) && !EqualityComparer<TId>.Default.Equals(u, b.To))
                    {
                        var candidate = uLayer + 1;
                        if (candidate > layers[b.To])
                        {
                            layers[b.To] = candidate;
                        }
                    }
                }
            }

            return layers;
        }

        // Cycle fallback: BFS layers from minimum in-degree nodes
        var remaining = new HashSet<TId>(vertexSet);
        var layerIdx = 0;
        var roots = remaining
            .Where(id => ModelingGraphs.Graph.inBindings(id, induced).IsEmpty)
            .OrderBy(id => priority?.Invoke(id) ?? 0)
            .ThenBy(formatId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (roots.Count == 0)
        {
            roots.Add(remaining
                .OrderBy(id => ModelingGraphs.Graph.inBindings(id, induced).Length)
                .ThenBy(id => priority?.Invoke(id) ?? 0)
                .ThenBy(formatId, StringComparer.OrdinalIgnoreCase)
                .First());
        }

        foreach (var bfsLayer in ModelingGraphs.GraphTraversal.bfsLayers(
            ModelingGraphs.TraversalDirection.Forward,
            FSharpOption<int>.None,
            roots,
            induced))
        {
            var placedAny = false;
            foreach (var id in bfsLayer)
            {
                if (remaining.Remove(id))
                {
                    layers[id] = layerIdx;
                    placedAny = true;
                }
            }

            if (placedAny)
            {
                layerIdx++;
            }
        }

        while (remaining.Count > 0)
        {
            var seed = remaining
                .OrderBy(id => priority?.Invoke(id) ?? 0)
                .ThenBy(formatId, StringComparer.OrdinalIgnoreCase)
                .First();
            foreach (var bfsLayer in ModelingGraphs.GraphTraversal.bfsLayers(
                ModelingGraphs.TraversalDirection.Forward,
                FSharpOption<int>.None,
                new[] { seed },
                induced))
            {
                var placedAny = false;
                foreach (var id in bfsLayer)
                {
                    if (remaining.Remove(id))
                    {
                        layers[id] = layerIdx;
                        placedAny = true;
                    }
                }

                if (placedAny)
                {
                    layerIdx++;
                }
            }
        }

        return layers;
    }

    private static List<List<TId>> FindWeakComponents<TId, TNode, TEdge>(
        IEnumerable<TId> vertices,
        ModelingGraphs.Graph<TId, TNode, TEdge> graph,
        Func<TId, string> formatId)
        where TId : notnull
    {
        var remaining = new HashSet<TId>(vertices);
        var components = new List<List<TId>>();

        while (remaining.Count > 0)
        {
            var seed = remaining.OrderBy(formatId, StringComparer.OrdinalIgnoreCase).First();
            var reached = ModelingGraphs.GraphTraversal.reachable(
                ModelingGraphs.TraversalDirection.Undirected,
                new[] { seed },
                graph);

            var comp = new List<TId>();
            foreach (var id in reached)
            {
                if (remaining.Remove(id))
                {
                    comp.Add(id);
                }
            }

            if (comp.Count == 0 && remaining.Remove(seed))
            {
                comp.Add(seed);
            }

            components.Add(comp);
        }

        return components;
    }

    private static Dictionary<TId, int> OrderLayersBarycenter<TId, TNode, TEdge>(
        Dictionary<TId, int> nodeLayers,
        ModelingGraphs.Graph<TId, TNode, TEdge> fullGraph,
        Func<TId, string> formatId,
        Func<TId, int>? priority = null)
        where TId : notnull
    {
        var rows = new Dictionary<TId, int>();
        if (nodeLayers.Count == 0)
        {
            return rows;
        }

        var byLayer = nodeLayers
            .GroupBy(kv => kv.Value)
            .OrderBy(g => g.Key)
            .ToDictionary(
                g => g.Key,
                g => g.Select(kv => kv.Key)
                    .OrderBy(id => priority?.Invoke(id) ?? 0)
                    .ThenBy(formatId, StringComparer.OrdinalIgnoreCase)
                    .ToList());

        foreach (var (_, list) in byLayer)
        {
            for (var i = 0; i < list.Count; i++)
            {
                rows[list[i]] = i;
            }
        }

        var layerKeys = byLayer.Keys.OrderBy(k => k).ToList();

        // Two sweeps (forward then backward) to align connected neighbors and reduce edge crossings.
        for (var pass = 0; pass < 2; pass++)
        {
            var sweep = pass == 0 ? layerKeys : layerKeys.AsEnumerable().Reverse().ToList();
            foreach (var layer in sweep)
            {
                var list = byLayer[layer];
                if (list.Count <= 1)
                {
                    continue;
                }

                list.Sort((a, b) =>
                {
                    double Score(TId id)
                    {
                        var neighborRows = new List<int>();
                        if (pass == 0)
                        {
                            foreach (var e in ModelingGraphs.Graph.inBindings(id, fullGraph))
                            {
                                if (nodeLayers.TryGetValue(e.From, out var fl) && fl < layer && rows.TryGetValue(e.From, out var r))
                                {
                                    neighborRows.Add(r);
                                }
                            }
                        }
                        else
                        {
                            foreach (var e in ModelingGraphs.Graph.outBindings(id, fullGraph))
                            {
                                if (nodeLayers.TryGetValue(e.To, out var tl) && tl > layer && rows.TryGetValue(e.To, out var r))
                                {
                                    neighborRows.Add(r);
                                }
                            }
                        }

                        return neighborRows.Count > 0 ? neighborRows.Average() : rows[id];
                    }

                    var cmp = Score(a).CompareTo(Score(b));
                    if (cmp != 0)
                    {
                        return cmp;
                    }

                    var pa = priority?.Invoke(a) ?? 0;
                    var pb = priority?.Invoke(b) ?? 0;
                    cmp = pa.CompareTo(pb);
                    return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(formatId(a), formatId(b));
                });

                for (var i = 0; i < list.Count; i++)
                {
                    rows[list[i]] = i;
                }
            }
        }

        return rows;
    }

    private static string BuildFlowGraphOption(FlowGraph graph, string? focusSymbol = null)
    {
        var categories = new[]
        {
            new { name = "Source", itemStyle = new { color = "#10b981" } },
            new { name = "Transformer", itemStyle = new { color = "#3b82f6" } },
            new { name = "Composite", itemStyle = new { color = "#a855f7" } },
        };

        int Priority(FlowNodeId id) =>
            graph.Nodes.TryGetValue(id, out var node)
                ? (node.Kind.IsSource ? 0 : node.Kind.IsComposite ? 2 : 1)
                : 3;

        var components = FindWeakComponents(graph.Nodes.Keys, graph.Graph, FlowNodeIdModule.value);

        var laidOutComponents = components
            .Select(comp =>
            {
                var compLayers = ComputeLongestDagLayers(comp, graph.Graph, FlowNodeIdModule.value, Priority);
                var compRows = OrderLayersBarycenter(compLayers, graph.Graph, FlowNodeIdModule.value, Priority);
                var widthCols = compLayers.Values.DefaultIfEmpty(0).Max() + 1;
                var layerHeights = compLayers
                    .GroupBy(kv => kv.Value)
                    .Select(g => g.Count())
                    .DefaultIfEmpty(1);
                var heightRows = layerHeights.Max();
                var minId = comp.Select(FlowNodeIdModule.value).OrderBy(s => s, StringComparer.OrdinalIgnoreCase).First();
                return (comp, compLayers, compRows, widthCols, heightRows, minId);
            })
            .OrderByDescending(c => c.widthCols)
            .ThenByDescending(c => c.comp.Count)
            .ThenBy(c => c.minId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Pack independent components into balanced macro-columns suited to the vertical Studio inspector pane.
        var totalHeightRows = laidOutComponents.Sum(c => c.heightRows);
        var avgWidthCols = laidOutComponents.Count == 0 ? 1 : laidOutComponents.Average(c => (double)c.widthCols);
        var targetMacroHeight = Math.Max(8, (int)Math.Ceiling(Math.Sqrt(totalHeightRows * avgWidthCols * 2.4)));

        const int colStep = 240;
        const int rowStep = 86;
        const int macroColGap = 110;
        const int componentGapY = 26;

        var worldCoords = new Dictionary<FlowNodeId, (int X, int Y)>();
        var cursorX = 100;
        var cursorY = 70;
        var currentMacroColWidth = 0;
        var rowsInCurrentMacroCol = 0;

        foreach (var item in laidOutComponents)
        {
            if (rowsInCurrentMacroCol > 0 && rowsInCurrentMacroCol + item.heightRows > targetMacroHeight)
            {
                cursorX += currentMacroColWidth * colStep + macroColGap;
                cursorY = 70;
                currentMacroColWidth = 0;
                rowsInCurrentMacroCol = 0;
            }

            var layerSizes = item.compLayers
                .GroupBy(kv => kv.Value)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var id in item.comp)
            {
                var layer = item.compLayers[id];
                var row = item.compRows[id];
                var rowsInLayer = layerSizes.GetValueOrDefault(layer, 1);
                var yOffset = (item.heightRows - rowsInLayer) * rowStep / 2;
                worldCoords[id] = (cursorX + layer * colStep, cursorY + yOffset + row * rowStep);
            }

            cursorY += item.heightRows * rowStep + componentGapY;
            currentMacroColWidth = Math.Max(currentMacroColWidth, item.widthCols);
            rowsInCurrentMacroCol += item.heightRows;
        }

        var nodes = new List<object>();
        foreach (var n in graph.Nodes.Values.OrderBy(n => FlowNodeIdModule.value(n.Id), StringComparer.OrdinalIgnoreCase))
        {
            var (x, y) = worldCoords[n.Id];
            var nodeId = FlowNodeIdModule.value(n.Id);
            var isFocused = !string.IsNullOrWhiteSpace(focusSymbol) && nodeId.Equals(focusSymbol, StringComparison.OrdinalIgnoreCase);
            var outPorts = string.Join(", ", n.Outputs.Select(p => $"{PortNameModule.value(p.Name)}: {FormatPortType(p.Type)}"));
            var category = n.Kind.IsSource ? 0 : n.Kind.IsComposite ? 2 : 1;
            var roleLabel = n.Kind.IsSource ? "source" : n.Kind.IsComposite ? "flow" : "transformer";
            nodes.Add(new
            {
                id = nodeId,
                name = nodeId,
                category,
                x,
                y,
                symbol = "roundRect",
                symbolSize = isFocused
                    ? (n.Kind.IsSource ? new[] { 176, 44 } : new[] { 182, 44 })
                    : (n.Kind.IsSource ? new[] { 155, 38 } : new[] { 165, 38 }),
                itemStyle = isFocused ? new { borderColor = "#fbbf24", borderWidth = 3 } : null,
                value = $"{roleLabel} {nodeId} → [{outPorts}]",
            });
        }

        var showEdgeLabels = graph.Edges.Length <= 40 || !string.IsNullOrWhiteSpace(focusSymbol);
        var links = graph.Edges
            .Select(e =>
            {
                var fromPort = PortNameModule.value(e.From.PortName);
                var toPort = PortNameModule.value(e.To.PortName);
                return new
                {
                    source = FlowNodeIdModule.value(e.From.NodeId),
                    target = FlowNodeIdModule.value(e.To.NodeId),
                    value = $"{fromPort} → {toPort}",
                    label = new
                    {
                        show = showEdgeLabels,
                        formatter = $"{fromPort} → {toPort}",
                        fontSize = 10,
                        color = "#94a3b8",
                    },
                    lineStyle = new
                    {
                        color = "#38bdf8",
                        width = 2,
                        curveness = 0.12,
                    },
                };
            }).Cast<object>().ToList();

        return SerializeGraphOption("FlowGraph (Data Plane)", categories, nodes, links);
    }

    private static string BuildWiringGraphOption(WiringGraph graph, string? focusSymbol = null)
    {
        var categories = new[]
        {
            new { name = "RowType", itemStyle = new { color = "#14b8a6" } },
            new { name = "Filter", itemStyle = new { color = "#f59e0b" } },
            new { name = "Flow / Source", itemStyle = new { color = "#10b981" } },
            new { name = "Card / Group", itemStyle = new { color = "#3b82f6" } },
            new { name = "Slot", itemStyle = new { color = "#6366f1" } },
            new { name = "Chrome / Page", itemStyle = new { color = "#ec4899" } },
        };

        int CategoryOf(WiringNodeKind kind)
        {
            if (kind.IsRowType) return 0;
            if (kind.IsFilter) return 1;
            if (kind.IsModuleNode) return 2;
            if (kind.IsCard || kind.IsGroup || kind.IsNest) return 3;
            if (kind.IsSlot) return 4;
            return 5;
        }

        int Priority(WiringNodeId id) =>
            graph.Nodes.TryGetValue(id, out var node) ? CategoryOf(node.Kind) : 6;

        // 1. Separate completely isolated structural nodes (e.g. unlinked Group/Nest) so they don't bloat Layer 0.
        var connectedNodes = new List<WiringNodeId>();
        var isolatedNodes = new List<WiringNodeId>();
        foreach (var id in graph.Nodes.Keys)
        {
            if (ModelingGraphs.Graph.inBindings(id, graph.Graph).IsEmpty &&
                ModelingGraphs.Graph.outBindings(id, graph.Graph).IsEmpty)
            {
                isolatedNodes.Add(id);
            }
            else
            {
                connectedNodes.Add(id);
            }
        }

        // 2. Layer connected backbone using Flow + Route edges ONLY (avoids TypeBind collapsing Source+Transformer and Event cycles).
        var backboneEdges = ModelingGraphs.Graph.filterEdges(
            FuncConvert.FromFunc<ModelingGraphs.EdgeBinding<AIGuiders.Platform.Modeling.Core.Identity.Identity<WiringNodeEntity, SymbolName>, WiringEdge>, bool>(
                b => b.Edge.Kind.IsFlow || b.Edge.Kind.IsRoute),
            graph.Graph);

        var backboneVertices = new HashSet<WiringNodeId>();
        foreach (var b in backboneEdges.Bindings)
        {
            if (graph.Nodes.ContainsKey(b.From)) backboneVertices.Add(b.From);
            if (graph.Nodes.ContainsKey(b.To)) backboneVertices.Add(b.To);
        }

        var nodeLayers = ComputeLongestDagLayers(backboneVertices, backboneEdges, WiringNodeIdModule.value, Priority);

        // 3. Place RowType schema nodes in a dedicated leftmost schema column (-1).
        foreach (var id in connectedNodes)
        {
            if (nodeLayers.ContainsKey(id) || !graph.Nodes.TryGetValue(id, out var node) || !node.Kind.IsRowType)
            {
                continue;
            }

            nodeLayers[id] = -1;
        }

        // 4. Place Card nodes without Flow/Route edges alongside their slots (or at layer 2).
        foreach (var id in connectedNodes)
        {
            if (nodeLayers.ContainsKey(id) || !graph.Nodes.TryGetValue(id, out var node) || !node.Kind.IsCard)
            {
                continue;
            }

            var cardId = WiringNodeIdModule.value(id);
            var cardScope = $"card:{cardId}";
            var slotLayers = graph.Nodes.Values
                .Where(n => n.Kind.IsSlot &&
                            nodeLayers.ContainsKey(n.Id) &&
                            ((FSharpOption<string>.get_IsSome(n.Scope) && n.Scope.Value.Equals(cardScope, StringComparison.OrdinalIgnoreCase)) ||
                             WiringNodeIdModule.value(n.Id).StartsWith(cardId + ".", StringComparison.OrdinalIgnoreCase)))
                .Select(n => nodeLayers[n.Id])
                .ToList();
            nodeLayers[id] = slotLayers.Count > 0 ? slotLayers.Max() : 2;
        }

        // 5. Place remaining connected nodes: Event targets (Page / Phase) to the right of sources; Event-only Slots at layer >= 2.
        foreach (var id in connectedNodes)
        {
            if (nodeLayers.ContainsKey(id))
            {
                continue;
            }

            var isSlot = graph.Nodes.TryGetValue(id, out var node) && node.Kind.IsSlot;
            var sourceLayers = ModelingGraphs.Graph.inBindings(id, graph.Graph)
                .Where(b => nodeLayers.ContainsKey(b.From))
                .Select(b => nodeLayers[b.From])
                .ToList();
            if (sourceLayers.Count > 0)
            {
                nodeLayers[id] = Math.Max(isSlot ? 2 : 0, sourceLayers.Max() + 1);
            }
            else if (isSlot)
            {
                nodeLayers[id] = 2;
            }
            else
            {
                var targetLayers = ModelingGraphs.Graph.outBindings(id, graph.Graph)
                    .Where(b => nodeLayers.ContainsKey(b.To))
                    .Select(b => nodeLayers[b.To])
                    .ToList();
                nodeLayers[id] = targetLayers.Count > 0 ? Math.Max(0, targetLayers.Min() - 1) : 0;
            }
        }

        // Normalize minimum layer to 0.
        if (nodeLayers.Count > 0)
        {
            var minLayer = nodeLayers.Values.Min();
            if (minLayer != 0)
            {
                foreach (var key in nodeLayers.Keys.ToList())
                {
                    nodeLayers[key] -= minLayer;
                }
            }
        }

        var nodeRows = OrderLayersBarycenter(nodeLayers, graph.Graph, WiringNodeIdModule.value, Priority);

        // Wrap very tall layers (> maxRowsPerSubCol) into compact horizontal sub-columns so large WiringGraphs stay legible in ECharts.
        var layerGroups = nodeLayers
            .GroupBy(kv => kv.Value)
            .OrderBy(g => g.Key)
            .ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).OrderBy(id => nodeRows[id]).ToList());

        const int maxRowsPerSubCol = 16;
        const int subColStep = 178;
        const int layerGap = 240;
        const int rowStep = 54;

        var layerStartX = new Dictionary<int, int>();
        var cursorX = 90;
        var maxLayerHeight = 0;

        foreach (var (layer, list) in layerGroups)
        {
            layerStartX[layer] = cursorX;
            var subCols = (int)Math.Ceiling(list.Count / (double)maxRowsPerSubCol);
            var rowsInSubCol = subCols > 1 ? (int)Math.Ceiling(list.Count / (double)subCols) : list.Count;
            maxLayerHeight = Math.Max(maxLayerHeight, rowsInSubCol);
            cursorX += (subCols - 1) * subColStep + layerGap;
        }

        var worldCoords = new Dictionary<WiringNodeId, (int X, int Y)>();
        foreach (var (layer, list) in layerGroups)
        {
            var subCols = (int)Math.Ceiling(list.Count / (double)maxRowsPerSubCol);
            var rowsPerSubCol = subCols > 1 ? (int)Math.Ceiling(list.Count / (double)subCols) : list.Count;
            var yOffset = (maxLayerHeight - rowsPerSubCol) * rowStep / 2;

            for (var i = 0; i < list.Count; i++)
            {
                var subCol = i / rowsPerSubCol;
                var subRow = i % rowsPerSubCol;
                worldCoords[list[i]] = (
                    layerStartX[layer] + subCol * subColStep,
                    65 + yOffset + subRow * rowStep);
            }
        }

        // Place isolated structural nodes (Group/Nest/etc.) in a tidy grid below the connected graph.
        if (isolatedNodes.Count > 0)
        {
            var orderedIso = isolatedNodes
                .OrderBy(Priority)
                .ThenBy(WiringNodeIdModule.value, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var baseY = connectedNodes.Count == 0 ? 65 : 65 + maxLayerHeight * rowStep + 60;
            var totalGraphWidth = Math.Max(900, cursorX - 90);
            var isoCols = Math.Max(3, totalGraphWidth / 180);
            for (var i = 0; i < orderedIso.Count; i++)
            {
                worldCoords[orderedIso[i]] = (90 + (i % isoCols) * 180, baseY + (i / isoCols) * 50);
            }
        }

        var nodes = new List<object>();
        foreach (var n in graph.Nodes.Values.OrderBy(n => WiringNodeIdModule.value(n.Id), StringComparer.OrdinalIgnoreCase))
        {
            var (x, y) = worldCoords[n.Id];
            var nodeId = WiringNodeIdModule.value(n.Id);
            var isFocused = !string.IsNullOrWhiteSpace(focusSymbol) && nodeId.Equals(focusSymbol, StringComparison.OrdinalIgnoreCase);
            var scope = FSharpOption<string>.get_IsSome(n.Scope) ? n.Scope.Value : "";
            nodes.Add(new
            {
                id = nodeId,
                name = nodeId,
                category = CategoryOf(n.Kind),
                x,
                y,
                symbol = "roundRect",
                symbolSize = isFocused ? new[] { 166, 36 } : new[] { 148, 30 },
                itemStyle = isFocused ? new { borderColor = "#fbbf24", borderWidth = 3 } : null,
                value = $"{n.Kind} ({scope})",
            });
        }

        var showEdgeLabels = graph.Edges.Length <= 35 || !string.IsNullOrWhiteSpace(focusSymbol);
        var links = graph.Edges
            .Select(e =>
        {
            var fromPort = e.FromPort?.Value is { } fp ? PortNameModule.value(fp) : "";
            var toPort = e.ToPort?.Value is { } tp ? PortNameModule.value(tp) : "";
            var labelText = string.IsNullOrEmpty(fromPort) && string.IsNullOrEmpty(toPort)
                ? e.Kind.ToString()
                : $"{fromPort} → {toPort}".Trim(' ', '→');
            var edgeColor = e.Kind.IsFlow ? "#10b981" : e.Kind.IsEvent ? "#f97316" : e.Kind.IsTypeBind ? "#14b8a6" : "#60a5fa";

            return new
            {
                source = WiringNodeIdModule.value(e.From),
                target = WiringNodeIdModule.value(e.To),
                value = labelText,
                label = new
                {
                    show = showEdgeLabels && (!string.IsNullOrEmpty(fromPort) || e.Kind.IsEvent),
                    formatter = labelText,
                    fontSize = 9,
                    color = "#94a3b8",
                },
                lineStyle = new
                {
                    color = edgeColor,
                    width = e.Kind.IsFlow ? 2.0 : 1.3,
                    opacity = e.Kind.IsTypeBind && !showEdgeLabels ? 0.35 : 0.85,
                    type = e.Kind.IsEvent ? "dashed" : "solid",
                    curveness = 0.12,
                },
            };
        }).Cast<object>().ToList();

        return SerializeGraphOption("WiringGraph (Document IR)", categories, nodes, links);
    }

    private static string BuildConceptAstGraphOption(StudioDocumentInspection inspection)
    {
        var categories = new[]
        {
            new { name = "Module / Outline", itemStyle = new { color = "#3b82f6" } },
            new { name = "Diagram", itemStyle = new { color = "#10b981" } },
            new { name = "FormField", itemStyle = new { color = "#f59e0b" } },
        };

        var snapNodes = inspection.Snapshot.Nodes.Values
            .OrderBy(n => n.Start)
            .Take(60)
            .ToList();

        var includedIds = snapNodes.Select(n => n.Id).ToHashSet();
        var children = snapNodes.ToDictionary(n => n.Id, _ => new List<DocumentNode>());
        var roots = new List<DocumentNode>();

        foreach (var n in snapNodes)
        {
            var hasParent = FSharpOption<
                AIGuiders.Platform.Modeling.Core.Identity.Identity<
                    AIGuiders.Platform.Modeling.Core.Identity.SyntaxNode,
                    AIGuiders.Platform.Modeling.Core.Identity.NumericId>>.get_IsSome(n.Parent);

            if (hasParent && n.Parent is not null && includedIds.Contains(n.Parent.Value))
            {
                children[n.Parent.Value].Add(n);
            }
            else
            {
                roots.Add(n);
            }
        }

        var nodes = new List<object>();
        var links = new List<object>();
        var rowCounter = 0;

        void Visit(DocumentNode node, int depth)
        {
            var row = rowCounter++;
            var idStr = node.Start.ToString();
            nodes.Add(new
            {
                id = idStr,
                name = $"{node.Name} @{node.Start}",
                category = depth == 0 ? 0 : depth == 1 ? 1 : 2,
                x = 110 + depth * 230,
                y = 65 + row * 48,
                symbol = "roundRect",
                symbolSize = new[] { 170, 30 },
                value = $"[{node.Start}..{node.End}]",
            });

            foreach (var child in children[node.Id])
            {
                links.Add(new
                {
                    source = idStr,
                    target = child.Start.ToString(),
                    lineStyle = new { color = "#64748b", width = 1.4, curveness = 0.1 },
                });
                Visit(child, depth + 1);
            }
        }

        foreach (var root in roots)
        {
            Visit(root, 0);
        }

        return SerializeGraphOption("CodeCenter ConceptGraph", categories, nodes, links);
    }

    private static string SerializeGraphOption(
        string title,
        object categories,
        List<object> nodes,
        List<object> links)
    {
        var option = new
        {
            backgroundColor = "transparent",
            tooltip = new { trigger = "item" },
            legend = new[]
            {
                new
                {
                    top = 6,
                    left = 10,
                    textStyle = new { color = "#cbd5e1", fontSize = 11 },
                },
            },
            series = new[]
            {
                new
                {
                    name = title,
                    type = "graph",
                    layout = "none",
                    top = 74,
                    left = 56,
                    right = 56,
                    roam = true,
                    draggable = true,
                    focusNodeAdjacency = true,
                    edgeSymbol = new[] { "none", "arrow" },
                    edgeSymbolSize = new[] { 4, 8 },
                    categories,
                    data = nodes,
                    links,
                    label = new
                    {
                        show = true,
                        position = "inside",
                        color = "#f8fafc",
                        fontSize = 11,
                        overflow = "truncate",
                        width = 138,
                    },
                    emphasis = new
                    {
                        focus = "adjacency",
                        lineStyle = new { width = 3.5 },
                    },
                },
            },
        };

        return JsonSerializer.Serialize(option, JsonOptions);
    }

    private static string FormatPortType(DashPortType portType) =>
        portType.ToString();
}
