using System.Globalization;
using System.Text;
using Tomlyn;
using Tomlyn.Model;
using DashSpec.Execution.Runtime;

using DashSpec.Compiler.Contract;

namespace DashSpec.Execution.Parsing;

/// <summary>Loads <c>@diagramlibrary</c> TOML into a <see cref="SpecLibrary"/> (File/TOML side; quality/analyzers/data-acquisition-boundary keeps I/O out of Runtime).</summary>
public static class SpecLibraryLoader
{
    private static readonly TomlSerializerOptions TomlOptions = new()
    {
        DottedKeyHandling = TomlDottedKeyHandling.Literal,
    };

    private static readonly HashSet<string> DiagramPresetReservedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "kind",
        "presentation",
        "transform.series",
    };

    public static SpecLibrary LoadFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Spec library not found: {path}", path);
        }

        return Parse(File.ReadAllText(path, Encoding.UTF8));
    }

    public static SpecLibrary Parse(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        TomlTable root;
        try
        {
            root = TomlSerializer.Deserialize<TomlTable>(text, TomlOptions)
                ?? throw new DashSpecParseException("Spec library: empty TOML document.");
        }
        catch (TomlException ex)
        {
            throw new DashSpecParseException($"Spec library TOML: {ex.Message}");
        }

        var library = new SpecLibrary();
        VisitTable(root, string.Empty, library);
        return library;
    }

    public static SpecLibrary Parse(IReadOnlyList<string> lines) =>
        Parse(string.Join('\n', lines));

    private static void VisitTable(TomlTable table, string path, SpecLibrary library)
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var nested = new List<(string Key, TomlTable Child)>();

        foreach (var key in table.Keys)
        {
            var value = table[key];
            switch (value)
            {
                case TomlTable child:
                    nested.Add((key, child));
                    break;
                case TomlTableArray:
                    throw new DashSpecParseException(
                        $"Spec library section '{FormatPath(path)}': table arrays are not supported.");
                case TomlArray:
                    throw new DashSpecParseException(
                        $"Spec library section '{FormatPath(path)}': inline arrays are not supported.");
                default:
                    props[key] = ScalarToString(value);
                    break;
            }
        }

        if (props.Count > 0 && IsRegisteredSectionPath(path))
        {
            RegisterSection(library, path, props);
        }

        foreach (var (key, child) in nested)
        {
            var childPath = string.IsNullOrEmpty(path) ? key : $"{path}.{key}";
            VisitTable(child, childPath, library);
        }
    }

    private static bool IsRegisteredSectionPath(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        var parts = path.Split('.');
        return parts.Length switch
        {
            2 when parts[0] is "presentation" or "diagram" or "card" or "palette" => true,
            3 when parts[0] == "transform" && parts[1] == "series" => true,
            _ => false,
        };
    }

    private static void RegisterSection(
        SpecLibrary library,
        string section,
        IReadOnlyDictionary<string, string> props)
    {
        if (section.StartsWith("presentation.", StringComparison.OrdinalIgnoreCase))
        {
            var id = section["presentation.".Length..];
            library.RegisterPresentationPreset(id, props);
            return;
        }

        if (section.StartsWith("transform.series.", StringComparison.OrdinalIgnoreCase))
        {
            var id = section["transform.series.".Length..];
            library.RegisterSeriesTransformPreset(id, ParseSeriesTransformPreset(props, id));
            return;
        }

        if (section.StartsWith("diagram.", StringComparison.OrdinalIgnoreCase))
        {
            var id = section["diagram.".Length..];
            library.RegisterDiagramPreset(id, ParseDiagramPreset(props, id));
            return;
        }

        if (section.StartsWith("card.", StringComparison.OrdinalIgnoreCase))
        {
            var id = section["card.".Length..];
            library.RegisterCardPreset(id, ParseCardPreset(props, id));
            return;
        }

        if (section.StartsWith("palette.", StringComparison.OrdinalIgnoreCase))
        {
            var id = section["palette.".Length..];
            library.RegisterPalettePreset(id, props);
            return;
        }

        throw new DashSpecParseException($"Spec library: unknown section '[{section}]'.");
    }

    private static string FormatPath(string path) =>
        string.IsNullOrEmpty(path) ? "(root)" : path;

    private static string ScalarToString(object? value) =>
        value switch
        {
            null => string.Empty,
            string s => s,
            bool b => b ? "true" : "false",
            TomlDateTime dt => dt.ToString(),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty,
            _ => value.ToString() ?? string.Empty,
        };

    private static CardPreset ParseCardPreset(IReadOnlyDictionary<string, string> props, string id)
    {
        if (!props.TryGetValue("diagram", out var diagram) || string.IsNullOrWhiteSpace(diagram))
        {
            throw new DashSpecParseException($"card.{id}: 'diagram' is required.");
        }

        if (!props.TryGetValue("datasource", out var datasource) || string.IsNullOrWhiteSpace(datasource))
        {
            throw new DashSpecParseException($"card.{id}: 'datasource' is required.");
        }

        SqlReadOnlyValidator.ValidateViewReference(datasource);

        IReadOnlyList<string> bindFilters = [];
        if (props.TryGetValue("bind", out var rawBind) && !string.IsNullOrWhiteSpace(rawBind))
        {
            bindFilters = rawBind
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
        }

        return new CardPreset(
            diagram,
            new DataSourceDefinition
            {
                Kind = DataSourceKind.View,
                Value = datasource,
                SqlCarrier = Microsoft.FSharp.Core.FSharpOption<DataSourceSqlCarrier>.None,
                Sheet = Microsoft.FSharp.Core.FSharpOption<string>.None,
                RowsType = string.Empty,
                ProviderInfer = false,
                ProviderId = Microsoft.FSharp.Core.FSharpOption<string>.None,
            },
            bindFilters);
    }

    internal static string RenderOnDiagramMessage(string where) =>
        $"{where}: 'render' is not a diagram property — the renderer is chosen by the host ('render =' in the host module), not by the diagram.";

    private static DiagramPreset ParseDiagramPreset(IReadOnlyDictionary<string, string> props, string id)
    {
        if (!props.TryGetValue("kind", out var kind) || string.IsNullOrWhiteSpace(kind))
        {
            throw new DashSpecParseException($"diagram.{id}: 'kind' is required.");
        }

        try
        {
            DiagramKindRegistry.Resolve(kind);
        }
        catch (ArgumentException ex)
        {
            throw new DashSpecParseException($"diagram.{id}: {ex.Message}");
        }

        if (props.ContainsKey("render"))
        {
            throw new DashSpecParseException(RenderOnDiagramMessage($"diagram.{id}"));
        }

        props.TryGetValue("presentation", out var presentation);
        props.TryGetValue("transform.series", out var seriesTransform);

        var diagramProps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in props)
        {
            if (!DiagramPresetReservedKeys.Contains(key))
            {
                diagramProps[key] = value;
            }
        }

        return new DiagramPreset(
            kind,
            string.IsNullOrWhiteSpace(presentation) ? null : presentation,
            string.IsNullOrWhiteSpace(seriesTransform) ? null : seriesTransform,
            diagramProps);
    }

    private static SeriesTransformPreset ParseSeriesTransformPreset(
        IReadOnlyDictionary<string, string> props,
        string id)
    {
        if (!props.TryGetValue("max", out var rawMax) ||
            !int.TryParse(rawMax, out var max) ||
            max <= 0)
        {
            throw new DashSpecParseException(
                $"transform.series.{id}: 'max' must be a positive integer.");
        }

        props.TryGetValue("other", out var other);
        return new SeriesTransformPreset(max, string.IsNullOrWhiteSpace(other) ? "Other" : other);
    }
}
