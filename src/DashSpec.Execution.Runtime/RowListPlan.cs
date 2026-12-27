using DashSpec.Modeling.Parse.Document;
using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Execution.Runtime;

/// <summary>One role cell of a row template with its share of the twelve tracks (presentation/layout/row-template).</summary>
public sealed record RowTemplateCell(string Role, int Tracks);

/// <summary>A row template: the cells of one list item, weights normalized to twelve tracks.</summary>
public sealed record RowTemplate(string Name, IReadOnlyList<RowTemplateCell> Cells);

/// <summary>One placed cell of one list item: the role and its placement across viewport classes.</summary>
public sealed record RowListCell(string Role, PlacementVariants Placement);

/// <summary>One list item row: the cells of the template in its order.</summary>
public sealed record RowListRow(int Row, IReadOnlyList<RowListCell> Cells);

/// <summary>The ready plan of a list placed as a borderless table: one row per item (presentation/layout/row-template).</summary>
public sealed record RowListPlanValue(string TemplateName, IReadOnlyList<RowListRow> Rows);

/// <summary>
/// Builds the plan of a list placed as a borderless table from a row template and the number of
/// items known after data is read (presentation/layout/row-template). Columns align across every
/// row; the renderer fills the roles and does no layout math.
/// </summary>
public static class RowListPlan
{
    public const int GridColumns = 12;

    public static RowListPlanValue Plan(
        string templateName,
        LayoutBoardDefinition template,
        int itemCount,
        IReadOnlyCollection<string> filledRoles,
        string consumer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateName);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(filledRoles);
        ArgumentException.ThrowIfNullOrWhiteSpace(consumer);
        ArgumentOutOfRangeException.ThrowIfNegative(itemCount);

        var rowTemplate = Template(templateName, template);
        var filled = new HashSet<string>(filledRoles, StringComparer.OrdinalIgnoreCase);
        foreach (var cell in rowTemplate.Cells)
        {
            if (!filled.Contains(cell.Role))
            {
                throw new DashSpecParseException(
                    $"Row template '{templateName}': role '{cell.Role}' is not filled by {consumer}.");
            }
        }

        var rows = new List<RowListRow>(itemCount);
        for (var item = 0; item < itemCount; item++)
        {
            var row = item + 1;
            var cells = new List<RowListCell>(rowTemplate.Cells.Count);
            var column = 1;
            foreach (var cell in rowTemplate.Cells)
            {
                var wide = new PlacementDefinition(row, column, cell.Tracks);
                cells.Add(new RowListCell(cell.Role, new PlacementVariants
                {
                    Wide = wide,
                    Mid = wide,
                    Narrow = new PlacementDefinition(0, 0, 1),
                }));
                column += cell.Tracks;
            }

            rows.Add(new RowListRow(row, cells));
        }

        return new RowListPlanValue(templateName, rows);
    }

    public static RowTemplate Template(string name, LayoutBoardDefinition template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(template);

        var rows = template.Rows.ToList();
        if (rows.Count != 1)
        {
            throw new DashSpecParseException(
                $"Row template '{name}' must declare exactly one row of roles; got {rows.Count}.");
        }

        var cells = rows[0]
            .Select((cell, index) =>
            {
                var (role, weight) = LayoutBoardCellParser.parseCell(
                    cell, $"Row template '{name}'", gridRow: 1);
                return new RowTemplateCell(role, weight);
            })
            .ToList();
        if (cells.Count == 0)
        {
            throw new DashSpecParseException($"Row template '{name}' has no role cells.");
        }

        var tracks = AllocateTracks(
            cells.Select(cell => cell.Tracks).ToList(),
            GridColumns,
            $"Row template '{name}'");
        return new RowTemplate(name, cells
            .Select((cell, index) => new RowTemplateCell(cell.Role, tracks[index]))
            .ToList());
    }

    /// <summary>Relative weights become whole tracks with the board row rule: each cell takes its floor share, the last takes the rest; every cell gets at least one.</summary>
    internal static IReadOnlyList<int> AllocateTracks(IReadOnlyList<int> weights, int columns, string subject)
    {
        ArgumentNullException.ThrowIfNull(weights);
        if (columns <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }

        if (weights.Count == 0)
        {
            throw new DashSpecParseException($"{subject} requires at least one cell.");
        }

        if (weights.Count > columns)
        {
            throw new DashSpecParseException(
                $"{subject} has {weights.Count} cells; the row has {columns} tracks, every cell needs at least one.");
        }

        var totalWeight = weights.Sum(weight => Math.Max(weight, 1));
        var tracks = new int[weights.Count];
        var allocated = 0;
        for (var i = 0; i < weights.Count - 1; i++)
        {
            var span = Math.Max(1, columns * Math.Max(weights[i], 1) / totalWeight);
            tracks[i] = span;
            allocated += span;
        }

        var last = columns - allocated;
        if (last < 1)
        {
            throw new DashSpecParseException($"{subject} weights cannot be distributed over {columns} tracks.");
        }

        tracks[weights.Count - 1] = last;
        return tracks;
    }
}

/// <summary>
/// Row templates of a document: stdlib built-ins (<c>legend_row</c>, <c>legend_scale</c>) overlaid by
/// report modules of the same name imported with <c>import layouts</c> (presentation/layout/row-template).
/// </summary>
public static class RowTemplateCatalog
{
    private static readonly Lazy<IReadOnlyDictionary<string, LayoutBoardDefinition>> Builtins = new(LoadBuiltins);

    public static LayoutBoardDefinition? TryResolve(DashboardDocument document, string templateName)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(templateName);

        if (document.ResolvedRowLayouts.TryGetValue(templateName, out var authored))
        {
            return authored;
        }

        return Builtins.Value.TryGetValue(templateName, out var builtin) ? builtin : null;
    }

    public static LayoutBoardDefinition Resolve(DashboardDocument document, string templateName) =>
        TryResolve(document, templateName)
        ?? throw new DashSpecParseException($"Row template '{templateName}' is not declared — import its layout module (module layout {templateName} with scope row).");

    private static IReadOnlyDictionary<string, LayoutBoardDefinition> LoadBuiltins()
    {
        var templates = new Dictionary<string, LayoutBoardDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in UnitSource.embeddedUnitPaths()
                     .Where(path => path.StartsWith("stdlib/layouts/", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            var raw = UnitSource.tryReadRaw(path);
            if (raw is null || !Microsoft.FSharp.Core.FSharpOption<string>.get_IsSome(raw) || raw.Value is null)
            {
                continue;
            }

            AddTemplate(path, raw.Value, templates);
        }

        return templates;
    }

    private static void AddTemplate(
        string source,
        string text,
        Dictionary<string, LayoutBoardDefinition> templates)
    {
        var (kind, id) = UnitSource.tryKindAndId(text);
        if (!string.Equals(kind, "layout", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        var board = LayoutProjector.parseLayoutFile(text);
        if (board.ModuleScope is not null &&
            Microsoft.FSharp.Core.FSharpOption<LayoutScope>.get_IsSome(board.ModuleScope) &&
            board.ModuleScope.Value == LayoutScope.Row)
        {
            templates[id] = board;
        }
    }
}
