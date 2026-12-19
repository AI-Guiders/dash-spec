using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;
using DashSpec.Abstractions.Data;
using DashSpec.Modeling.Core;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// data/row-types/compiled-by-dsc / data/row-types/modular-typed-rows-in-wiring-graph: multi-assembly compiled row types registry.
/// Each <c>module types &lt;unit_id&gt;</c> (or <c>module flow &lt;flow_id&gt;</c>) compiles into its own
/// modular assembly <c>DashSpec.TypedRows.&lt;unit_id&gt;.dll</c>, and its graph origin
/// (<see cref="RowTypeOrigin"/>: <c>UnitId</c>, <c>Namespace</c>, <c>AssemblyName</c>) is stored
/// both in <see cref="WiringGraph.RowTypes"/> and here.
/// </summary>
public static class CompiledRowTypes
{
    private static readonly ConcurrentDictionary<string, Func<DashValue[], string[], object>> Factories =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, Type> Types =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, RowTypeOrigin> TypeOrigins =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, AssemblyLoadContext> Contexts =
        new(StringComparer.OrdinalIgnoreCase);

    public static string? LoadedFrom { get; private set; }

    public static IReadOnlyCollection<string> LoadedAssemblies => Contexts.Keys.ToList();

    public static IReadOnlyDictionary<string, RowTypeOrigin> Origins => TypeOrigins;

    public static RowTypeOrigin? TryGetOrigin(string rowTypeName) =>
        TypeOrigins.TryGetValue(rowTypeName, out var origin) ? origin : null;

    public static void Load(string assemblyPath) =>
        LoadCore(
            Path.GetFullPath(assemblyPath ?? throw new ArgumentNullException(nameof(assemblyPath))),
            ctx => ctx.LoadFromAssemblyPath(Path.GetFullPath(assemblyPath)),
            originOverride: null);

    public static void Load(string assemblyPath, byte[] assemblyBytes, RowTypeOrigin? originOverride = null)
    {
        ArgumentNullException.ThrowIfNull(assemblyPath);
        ArgumentNullException.ThrowIfNull(assemblyBytes);
        var key = assemblyPath.StartsWith("memory://", StringComparison.OrdinalIgnoreCase)
            ? assemblyPath
            : Path.GetFullPath(assemblyPath);
        LoadCore(
            key,
            ctx =>
            {
                using var stream = new MemoryStream(assemblyBytes, writable: false);
                return ctx.LoadFromStream(stream);
            },
            originOverride);
    }

    private static void LoadCore(
        string fullPath,
        Func<AssemblyLoadContext, Assembly> loader,
        RowTypeOrigin? originOverride)
    {
        if (Contexts.ContainsKey(fullPath))
        {
            return;
        }

        var context = new AssemblyLoadContext($"DashSpec.TypedRows:{Path.GetFileNameWithoutExtension(fullPath)}", isCollectible: false);
        var assembly = loader(context);
        var registry = assembly.GetType("DashSpec.TypedRows.RowTypeRegistry")
            ?? throw new InvalidOperationException(
                $"{fullPath}: RowTypeRegistry not found — is this a DashSpec.TypedRows assembly?");

        var create = registry.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)
            ?? throw new InvalidOperationException($"{fullPath}: RowTypeRegistry.Create not found.");

        var factory = create.CreateDelegate<Func<string, DashValue[], string[], object>>();
        var asmName = assembly.GetName().Name ?? Path.GetFileNameWithoutExtension(fullPath);

        foreach (var typeName in ListTypeNames(registry))
        {
            Factories[typeName] = (cells, names) => factory(typeName, cells, names);
            var clrType = assembly.GetExportedTypes()
                .FirstOrDefault(t =>
                    string.Equals(t.FullName, typeName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t.Name, typeName, StringComparison.OrdinalIgnoreCase))
                ?? assembly.GetType($"DashSpec.TypedRows.{typeName}")
                ?? typeof(object);
            Types[typeName] = clrType;
            if (!string.IsNullOrWhiteSpace(clrType.FullName))
            {
                Types[clrType.FullName] = clrType;
            }
            if (!string.IsNullOrWhiteSpace(clrType.Name))
            {
                Types[clrType.Name] = clrType;
            }

            RowTypeOrigin resolvedOrigin;
            if (originOverride is not null)
            {
                resolvedOrigin = originOverride;
            }
            else
            {
                var unitId = asmName.StartsWith("DashSpec.TypedRows.", StringComparison.OrdinalIgnoreCase)
                    ? asmName["DashSpec.TypedRows.".Length..]
                    : "default";
                var nsOpt = !string.IsNullOrWhiteSpace(clrType.Namespace) &&
                            !string.Equals(clrType.Namespace, "DashSpec.TypedRows", StringComparison.OrdinalIgnoreCase)
                    ? Microsoft.FSharp.Core.FSharpOption<string>.Some(clrType.Namespace)
                    : Microsoft.FSharp.Core.FSharpOption<string>.None;
                resolvedOrigin = new RowTypeOrigin(unitId, nsOpt, asmName);
            }

            TypeOrigins[typeName] = resolvedOrigin;
            if (!string.IsNullOrWhiteSpace(clrType.Name))
            {
                TypeOrigins[clrType.Name] = resolvedOrigin;
                TypeOrigins[$"{resolvedOrigin.UnitId}:{clrType.Name}"] = resolvedOrigin;
                Types[$"{resolvedOrigin.UnitId}:{clrType.Name}"] = clrType;
                Factories[$"{resolvedOrigin.UnitId}:{clrType.Name}"] = (cells, names) => factory(clrType.Name, cells, names);
            }
        }

        Contexts[fullPath] = context;
        LoadedFrom = fullPath;
    }

    public static bool Contains(string rowTypeName) => Factories.ContainsKey(rowTypeName);

    /// <summary>The compiled CLR type of a row type (for generic component instantiation).</summary>
    public static Type TypeOf(string rowTypeName) =>
        Types.TryGetValue(rowTypeName, out var type)
            ? type
            : throw new InvalidOperationException($"Row type '{rowTypeName}' is not compiled into TypedRows.");

    public static object Create(string rowTypeName, DashValue[] cells, string[] fieldNames) =>
        Factories.TryGetValue(rowTypeName, out var factory)
            ? factory(cells, fieldNames)
            : throw new InvalidOperationException($"Row type '{rowTypeName}' is not compiled into TypedRows.");

    private static IEnumerable<string> ListTypeNames(Type registry)
    {
        var field = registry.GetField("Factories", BindingFlags.NonPublic | BindingFlags.Static);
        if (field?.GetValue(null) is System.Collections.IDictionary map)
        {
            foreach (var key in map.Keys)
            {
                if (key is string name)
                {
                    yield return name;
                }
            }
        }
    }
}
