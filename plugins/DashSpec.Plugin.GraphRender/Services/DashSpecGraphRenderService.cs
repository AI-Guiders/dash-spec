#nullable enable

using System.Text;
using AIGuiders.Platform.Execution.Graphs.Mermaid;
using AIGuiders.Platform.Modeling.Graphs;
using DashSpec.Abstractions.Hosting;
using DashSpec.Abstractions.Viewer;
using DashSpec.Compiler.Contract;
using DashSpec.Composition.Plugins;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Parsing;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.DataFlow;
using DashSpec.Modeling.Parse.Project;
using Microsoft.FSharp.Core;
using FlowNodeId = AIGuiders.Platform.Modeling.Core.Identity.Identity<DashSpec.Modeling.Core.FlowNodeEntity, DashSpec.Modeling.Core.SymbolName>;

namespace DashSpec.Plugin.GraphRender.Services;

public sealed record GraphRenderCapabilities(
    bool MmdcAvailable,
    string? MmdcExecutablePath,
    string[] SupportedFormats,
    string[] SupportedEngines);

public sealed record GraphDocumentOutcome(
    bool Success,
    string GraphKind,
    string RelativePath,
    string? MermaidSource,
    MermaidRenderResult? RenderResult,
    string? ErrorMessage);

public sealed record FlowchartNode(string Id, string Label, WiringNodeKind Kind, string? Scope);
public sealed record FlowchartEdge(string From, string To, string Label, WiringEdgeKind Kind);

public sealed class DashSpecGraphRenderService(
    IViewerRuntimeContext runtimeContext,
    DashSpecParseOptionsProvider parseOptionsProvider,
    IReportCompiler reportCompiler,
    IMermaidGraphRenderer mermaidRenderer)
{
    public GraphRenderCapabilities GetCapabilities()
    {
        var exe = MmdcExecutableLocator.FindExecutable();
        return new GraphRenderCapabilities(
            !string.IsNullOrWhiteSpace(exe),
            exe,
            ["mmd", "svg", "png"],
            ["auto", "builtin-svg", "mmdc"]);
    }

    public string ResolveWorkspaceRoot()
    {
        var catalogPath = runtimeContext.CatalogFullPath;
        if (!string.IsNullOrWhiteSpace(catalogPath) && File.Exists(catalogPath))
        {
            return DashSpecProjectLocator.resolveProjectRoot(catalogPath);
        }

        if (!string.IsNullOrWhiteSpace(runtimeContext.DefaultSpecDirectory) &&
            Directory.Exists(runtimeContext.DefaultSpecDirectory))
        {
            return DashSpecProjectLocator.resolveProjectRoot(runtimeContext.DefaultSpecDirectory);
        }

        return AppContext.BaseDirectory;
    }

    public async Task<GraphDocumentOutcome> RenderModuleAsync(
        string relativePath,
        string? focusSymbol,
        MermaidOutputFormat? outputFormat,
        MermaidDirection? direction = null,
        MermaidRenderEngine engine = MermaidRenderEngine.Auto,
        bool includeTypes = false,
        bool groupByScope = false,
        CancellationToken ct = default)
    {
        var root = ResolveWorkspaceRoot();
        var normalizedRel = relativePath.Trim().TrimStart('/', '\\').Replace('\\', '/');
        var fullPath = Path.GetFullPath(Path.Combine(root, normalizedRel));
        if (!fullPath.StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase))
        {
            return new GraphDocumentOutcome(false, "none", normalizedRel, null, null, "Path escapes workspace root.");
        }

        if (!File.Exists(fullPath))
        {
            return new GraphDocumentOutcome(false, "none", normalizedRel, null, null, $"Spec file not found: {normalizedRel}");
        }

        var text = await File.ReadAllTextAsync(fullPath, Encoding.UTF8, ct);
        var corpus = DashSpecCompilerServicesHost.GetCorpus(root);
        var index = corpus.GetWorkspaceIndex();
        var unit = index.Units.FirstOrDefault(u =>
            string.Equals(
                Path.GetRelativePath(root, u.Path).Replace('\\', '/'),
                normalizedRel,
                StringComparison.OrdinalIgnoreCase));

        var kind = unit?.Kind ?? InferKindFromHeader(text);

        if (kind.Equals("flow", StringComparison.OrdinalIgnoreCase))
        {
            var flowModule = DataFlowProjector.parseModuleWithDefaults(
                text,
                corpus.GetTypeCatalog(),
                FSharpOption<DataFlowProviderBinding>.Some(DataFlowProviderBinding.Infer),
                "utc");

            var flowGraph = string.IsNullOrWhiteSpace(focusSymbol)
                ? flowModule.Graph
                : FlowGraphModule.sliceNeighborhood(focusSymbol, 2, flowModule.Graph);

            return await ProjectAndRenderFlowAsync(normalizedRel, flowGraph, outputFormat, direction, engine, ct);
        }

        if (kind.Equals("dashboard", StringComparison.OrdinalIgnoreCase) ||
            kind.Equals("section", StringComparison.OrdinalIgnoreCase) ||
            kind.Equals("tab", StringComparison.OrdinalIgnoreCase) ||
            kind.Equals("report", StringComparison.OrdinalIgnoreCase))
        {
            var runtimeOptions = parseOptionsProvider.CreateOptions();
            var parseOptions = new DashSpecParseOptions
            {
                MergeReferencedTabModules = kind.Equals("dashboard", StringComparison.OrdinalIgnoreCase) ||
                                            kind.Equals("report", StringComparison.OrdinalIgnoreCase),
                ExtensionBlockKeywords = runtimeOptions.ExtensionBlockKeywords,
                ExtensionBlockPluginIds = runtimeOptions.ExtensionBlockPluginIds,
                PhraseTemplates = runtimeOptions.PhraseTemplates,
                KnownActionHandlers = runtimeOptions.KnownActionHandlers,
                KnownInteractionHandlers = runtimeOptions.KnownInteractionHandlers,
                KnownClickSources = runtimeOptions.KnownClickSources,
            };

            var document = reportCompiler.Compile(text, Path.GetDirectoryName(fullPath), parseOptions).Document;
            var wiringGraph = string.IsNullOrWhiteSpace(focusSymbol)
                ? document.WiringGraph
                : WiringGraphModule.sliceNeighborhood(focusSymbol, 1, document.WiringGraph);

            return await ProjectAndRenderWiringAsync(
                normalizedRel,
                wiringGraph,
                outputFormat,
                direction,
                engine,
                includeTypes,
                groupByScope,
                ct);
        }

        return new GraphDocumentOutcome(
            false,
            kind,
            normalizedRel,
            null,
            null,
            $"Graph projection is available for flow / dashboard / section / tab / report modules (got '{kind}').");
    }

    public async Task<GraphDocumentOutcome> ProjectAndRenderFlowAsync(
        string label,
        FlowGraph flowGraph,
        MermaidOutputFormat? outputFormat,
        MermaidDirection? direction = null,
        MermaidRenderEngine engine = MermaidRenderEngine.Auto,
        CancellationToken ct = default)
    {
        var mermaidOpts = BuildFlowMermaidOptions(direction);
        var mermaidSource = GraphProjection.toMermaid(mermaidOpts, flowGraph.Graph);

        if (outputFormat is null)
        {
            return new GraphDocumentOutcome(true, "flow", label, mermaidSource, null, null);
        }

        var svgOpts = BuildFlowSvgOptions(label);
        var rendered = await mermaidRenderer.RenderGraphAsync(
            flowGraph.Graph,
            mermaidOpts,
            svgOpts,
            outputFormat.Value,
            new MermaidRenderOptions { Background = "#0b101b", Theme = "dark" },
            engine,
            ct);

        return new GraphDocumentOutcome(rendered.Success, "flow", label, mermaidSource, rendered, rendered.ErrorMessage);
    }

    public async Task<GraphDocumentOutcome> ProjectAndRenderWiringAsync(
        string label,
        WiringGraph wiringGraph,
        MermaidOutputFormat? outputFormat,
        MermaidDirection? direction = null,
        MermaidRenderEngine engine = MermaidRenderEngine.Auto,
        bool includeTypes = false,
        bool groupByScope = false,
        CancellationToken ct = default)
    {
        var flowView = BuildWiringFlowchartGraph(wiringGraph, includeTypes);
        var mermaidOpts = BuildWiringFlowchartMermaidOptions(direction, groupByScope, includeTypes);
        var mermaidSource = GraphProjection.toMermaid(mermaidOpts, flowView);

        if (outputFormat is null)
        {
            return new GraphDocumentOutcome(true, "wiring", label, mermaidSource, null, null);
        }

        var svgOpts = BuildWiringFlowchartSvgOptions(label);
        var rendered = await mermaidRenderer.RenderGraphAsync(
            flowView,
            mermaidOpts,
            svgOpts,
            outputFormat.Value,
            new MermaidRenderOptions { Background = "#0b101b", Theme = "dark" },
            engine,
            ct);

        return new GraphDocumentOutcome(rendered.Success, "wiring", label, mermaidSource, rendered, rendered.ErrorMessage);
    }

    /// <summary>
    /// Converts a <see cref="WiringGraph"/> into a clean Flowchart projection:
    /// qualifies implicit <c>__diagram__</c> slots per card scope, optionally hides schema metadata (<c>RowType</c>/<c>TypeBind</c>),
    /// and deduplicates parallel edges so the graph reads as a flow diagram rather than an architecture box diagram.
    /// </summary>
    public static Graph<string, FlowchartNode, FlowchartEdge> BuildWiringFlowchartGraph(
        WiringGraph wiringGraph,
        bool includeTypes = false)
    {
        var nodes = new Dictionary<string, FlowchartNode>(StringComparer.OrdinalIgnoreCase);

        static string QualifyNodeId(string rawId, string? scope)
        {
            if (rawId.Equals("__diagram__", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(scope) &&
                scope.StartsWith("card:", StringComparison.OrdinalIgnoreCase))
            {
                var cardId = scope["card:".Length..];
                return $"{cardId}.__diagram__";
            }

            return rawId;
        }

        foreach (var n in wiringGraph.Nodes.Values)
        {
            if (!includeTypes && n.Kind.IsRowType)
            {
                continue;
            }

            var rawId = WiringNodeIdModule.value(n.Id);
            var scope = FSharpOption<string>.get_IsSome(n.Scope) ? n.Scope.Value : null;
            var id = QualifyNodeId(rawId, scope);
            if (!nodes.ContainsKey(id))
            {
                nodes[id] = new FlowchartNode(id, id, n.Kind, scope);
            }
        }

        var seenEdges = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var edges = new List<FlowchartEdge>();

        foreach (var e in wiringGraph.Edges)
        {
            if (!includeTypes && e.Kind.IsTypeBind)
            {
                continue;
            }

            var edgeScope = FSharpOption<string>.get_IsSome(e.Scope) ? e.Scope.Value : null;
            var fromRaw = WiringNodeIdModule.value(e.From);
            var toRaw = WiringNodeIdModule.value(e.To);

            var fromScope = edgeScope ?? (wiringGraph.Nodes.TryGetValue(e.From, out var fn) && FSharpOption<string>.get_IsSome(fn.Scope) ? fn.Scope.Value : null);
            var toScope = edgeScope ?? (wiringGraph.Nodes.TryGetValue(e.To, out var tn) && FSharpOption<string>.get_IsSome(tn.Scope) ? tn.Scope.Value : null);

            var fromId = QualifyNodeId(fromRaw, fromScope);
            var toId = QualifyNodeId(toRaw, toScope);

            if (!nodes.ContainsKey(fromId) && wiringGraph.Nodes.TryGetValue(e.From, out var fromNode))
            {
                nodes[fromId] = new FlowchartNode(fromId, fromId, fromNode.Kind, fromScope);
            }

            if (!nodes.ContainsKey(toId) && wiringGraph.Nodes.TryGetValue(e.To, out var toNode))
            {
                nodes[toId] = new FlowchartNode(toId, toId, toNode.Kind, toScope);
            }

            if (!nodes.ContainsKey(fromId) || !nodes.ContainsKey(toId))
            {
                continue;
            }

            var fp = e.FromPort?.Value is { } fromP ? PortNameModule.value(fromP) : "";
            var tp = e.ToPort?.Value is { } toP ? PortNameModule.value(toP) : "";
            var label = string.IsNullOrEmpty(fp) && string.IsNullOrEmpty(tp)
                ? e.Kind.ToString()
                : fp.Equals(tp, StringComparison.OrdinalIgnoreCase)
                    ? fp
                    : $"{fp} -> {tp}".Trim(' ', '-', '>');

            var dedupKey = $"{fromId}|{toId}|{e.Kind}|{label}";
            if (seenEdges.Add(dedupKey))
            {
                edges.Add(new FlowchartEdge(fromId, toId, label, e.Kind));
            }
        }

        // Hide isolated structural nodes (e.g. unlinked layout groups) on the flowchart so only active flows show up.
        var connectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var edge in edges)
        {
            connectedIds.Add(edge.From);
            connectedIds.Add(edge.To);
        }

        var connectedNodes = connectedIds.Count > 0
            ? nodes.Values.Where(n => connectedIds.Contains(n.Id))
            : nodes.Values;

        return Graph.create(
            FuncConvert.FromFunc<FlowchartNode, string>(n => n.Id),
            FuncConvert.FromFunc<FlowchartEdge, Tuple<string, string>>(e => Tuple.Create(e.From, e.To)),
            connectedNodes,
            edges);
    }

    public static MermaidOptions<FlowNodeId, FlowNode, FlowEdge> BuildFlowMermaidOptions(MermaidDirection? direction = null) =>
        GraphProjectionOptionsBuilder.CreateMermaid<FlowNodeId, FlowNode, FlowEdge>(
            nodeLabel: (id, _) => FlowNodeIdModule.value(id),
            nodeId: FlowNodeIdModule.value,
            direction: direction ?? MermaidDirection.LR,
            layout: MermaidLayout.Elk,
            nodeShape: (_, n) => n.Kind.IsSource
                ? ("([\"", "\"])")
                : n.Kind.IsComposite
                    ? ("[[\"", "\"]]")
                    : ("(\"", "\")"),
            nodeClass: (_, n) => n.Kind.IsSource ? "dsSource" : n.Kind.IsComposite ? "dsComposite" : "dsTransformer",
            edgeLabel: b =>
            {
                var fp = PortNameModule.value(b.Edge.From.PortName);
                var tp = PortNameModule.value(b.Edge.To.PortName);
                return fp.Equals(tp, StringComparison.OrdinalIgnoreCase) ? fp : $"{fp} -> {tp}";
            },
            edgeStyle: _ => "stroke:#38bdf8,stroke-width:2px",
            classDefs:
            [
                ("dsSource", "fill:#065f46,stroke:#10b981,color:#f8fafc"),
                ("dsTransformer", "fill:#1e3a8a,stroke:#3b82f6,color:#f8fafc"),
                ("dsComposite", "fill:#581c87,stroke:#a855f7,color:#f8fafc"),
            ]);

    public static SvgOptions<FlowNodeId, FlowNode, FlowEdge> BuildFlowSvgOptions(string title) =>
        GraphProjectionOptionsBuilder.CreateSvg<FlowNodeId, FlowNode, FlowEdge>(
            formatId: FlowNodeIdModule.value,
            nodeLabel: (id, _) => FlowNodeIdModule.value(id),
            title: $"FlowGraph: {title}",
            nodeStyle: (_, n) => n.Kind.IsSource
                ? new SvgNodeStyle("#065f46", "#10b981", "#f8fafc")
                : n.Kind.IsComposite
                    ? new SvgNodeStyle("#581c87", "#a855f7", "#f8fafc")
                    : new SvgNodeStyle("#1e3a8a", "#3b82f6", "#f8fafc"),
            edgeLabel: b => $"{PortNameModule.value(b.Edge.From.PortName)} -> {PortNameModule.value(b.Edge.To.PortName)}",
            edgeColor: _ => "#38bdf8",
            priority: _ => 0);

    public static MermaidOptions<string, FlowchartNode, FlowchartEdge> BuildWiringFlowchartMermaidOptions(
        MermaidDirection? direction = null,
        bool groupByScope = false,
        bool includeTypes = false) =>
        GraphProjectionOptionsBuilder.CreateMermaid<string, FlowchartNode, FlowchartEdge>(
            nodeLabel: (_, n) => n.Label,
            nodeId: id => id,
            direction: direction ?? MermaidDirection.LR,
            layout: MermaidLayout.Elk,
            nodeShape: (_, n) =>
            {
                if (n.Kind.IsRowType) return ("[(\"", "\")]");
                if (n.Kind.IsFilter) return ("{{\"", "\"}}");
                if (n.Kind.IsModuleNode) return ("([\"", "\"])");
                if (n.Kind.IsCard || n.Kind.IsGroup || n.Kind.IsNest) return ("[[\"", "\"]]");
                if (n.Kind.IsSlot) return ("[\"", "\"]");
                return ("(\"", "\")");
            },
            nodeClass: (_, n) =>
            {
                if (n.Kind.IsRowType) return "dsRowType";
                if (n.Kind.IsFilter) return "dsFilter";
                if (n.Kind.IsModuleNode) return "dsModule";
                if (n.Kind.IsCard || n.Kind.IsGroup || n.Kind.IsNest) return "dsCard";
                if (n.Kind.IsSlot) return "dsSlot";
                return "dsChrome";
            },
            edgeArrow: b => b.Edge.Kind.IsEvent ? "-.->" : "-->",
            edgeLabel: b => b.Edge.Label,
            edgeStyle: b =>
            {
                if (b.Edge.Kind.IsFlow) return "stroke:#10b981,stroke-width:2px";
                if (b.Edge.Kind.IsEvent) return "stroke:#f97316,stroke-width:1.6px";
                if (b.Edge.Kind.IsTypeBind) return "stroke:#14b8a6,stroke-width:1.2px";
                return "stroke:#60a5fa,stroke-width:1.6px";
            },
            subgraph: groupByScope ? (_, n) => n.Scope : null,
            classDefs: includeTypes
                ? [
                    ("dsRowType", "fill:#134e4a,stroke:#14b8a6,color:#f8fafc"),
                    ("dsFilter", "fill:#78350f,stroke:#f59e0b,color:#f8fafc"),
                    ("dsModule", "fill:#065f46,stroke:#10b981,color:#f8fafc"),
                    ("dsCard", "fill:#1e3a8a,stroke:#3b82f6,color:#f8fafc"),
                    ("dsSlot", "fill:#312e81,stroke:#6366f1,color:#f8fafc"),
                    ("dsChrome", "fill:#831843,stroke:#ec4899,color:#f8fafc"),
                ]
                : [
                    ("dsFilter", "fill:#78350f,stroke:#f59e0b,color:#f8fafc"),
                    ("dsModule", "fill:#065f46,stroke:#10b981,color:#f8fafc"),
                    ("dsCard", "fill:#1e3a8a,stroke:#3b82f6,color:#f8fafc"),
                    ("dsSlot", "fill:#312e81,stroke:#6366f1,color:#f8fafc"),
                    ("dsChrome", "fill:#831843,stroke:#ec4899,color:#f8fafc"),
                ]);

    public static SvgOptions<string, FlowchartNode, FlowchartEdge> BuildWiringFlowchartSvgOptions(string title) =>
        GraphProjectionOptionsBuilder.CreateSvg<string, FlowchartNode, FlowchartEdge>(
            formatId: id => id,
            nodeLabel: (_, n) => n.Label,
            title: $"Flowchart: {title}",
            nodeStyle: (_, n) =>
            {
                if (n.Kind.IsRowType) return new SvgNodeStyle("#134e4a", "#14b8a6", "#f8fafc");
                if (n.Kind.IsFilter) return new SvgNodeStyle("#78350f", "#f59e0b", "#f8fafc");
                if (n.Kind.IsModuleNode) return new SvgNodeStyle("#065f46", "#10b981", "#f8fafc");
                if (n.Kind.IsCard || n.Kind.IsGroup || n.Kind.IsNest) return new SvgNodeStyle("#1e3a8a", "#3b82f6", "#f8fafc");
                if (n.Kind.IsSlot) return new SvgNodeStyle("#312e81", "#6366f1", "#f8fafc");
                return new SvgNodeStyle("#831843", "#ec4899", "#f8fafc");
            },
            edgeLabel: b => b.Edge.Label,
            edgeColor: b => b.Edge.Kind.IsFlow
                ? "#10b981"
                : b.Edge.Kind.IsEvent
                    ? "#f97316"
                    : b.Edge.Kind.IsTypeBind
                        ? "#14b8a6"
                        : "#60a5fa",
            priority: _ => 0);

    private static string InferKindFromHeader(string text)
    {
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("module ", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return parts.Length >= 2 ? parts[1] : "";
            }

            break;
        }

        return "";
    }
}
