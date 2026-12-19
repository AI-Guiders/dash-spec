namespace DashSpec.Execution.Parsing;

/// <summary>Import / glob merge order (language/document/authoring-layers, compiler/resolution/registry).</summary>
public static class ImportMergePolicy
{
    /// <summary>Deterministic glob expansion order — ordinal ignore-case full path.</summary>
    public static IReadOnlyList<string> OrderGlobPaths(IEnumerable<string> paths) =>
        paths
            .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
