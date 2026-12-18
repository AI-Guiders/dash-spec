using System.Globalization;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse;
using DashSpec.Modeling.Parse.Diagram;
using Microsoft.FSharp.Collections;

namespace DashSpec.Plugin.Input;

/// <summary>One setting of a form as the viewer edits it.</summary>
public sealed record FormField(
    string Target,
    string Property,
    string Label,
    ViewerInputKind Input,
    string? Value,
    int? Min,
    int? Max,
    IReadOnlyList<string> Options);

/// <summary>Payload of the form family: the settings a data sink holds, one per row, and the sink they come from.</summary>
public sealed record FormCardPayload(string SinkId, IReadOnlyList<FormField> Fields);

/// <summary>
/// The form family (dash/input/input-module). Its rows come from a data sink: one row is one setting, named by
/// <c>target</c> (a diagram kind or family) and <c>property</c>; the label is the module-texts entry of the setting.
/// </summary>
public static class FormFamily
{
    public const string Id = "form";
    public const string KindId = "form";

    public static FamilyKey<FormCardPayload> Key { get; } = new(Id);

    private static readonly string[] Columns = ["target", "property", "value", "input", "min", "max", "options"];

    /// <summary>Declares the family in the language and its builder in the pipeline; declaring it again is harmless.</summary>
    public static void Declare()
    {
        DataFamilyRegistry.declare(new DataFamilyDescriptor(Id, FSharpList<PropertySchemas.PropertySpec>.Empty, false, true));
        DataFamilyBuilders.Declare(Id, BuildAsync);
    }

    private static Task<FormCardPayload> BuildAsync(FamilyBuildContext context)
    {
        var batch = context.Rows;
        var sinkId = context.Card.DataSource.Value;
        foreach (var column in Columns)
        {
            if (!batch.Schema.FieldOrdinals.ContainsKey(column))
            {
                throw new InvalidOperationException(
                    $"Data sink '{sinkId}' has no column '{column}': a form reads rows of ({string.Join(", ", Columns)}).");
            }
        }

        // The card names the diagram kinds or families it shows (target = heatmap, table); none means all of them.
        var targets = context.Card.Diagram.Properties.TryGetValue("target", out var named)
            ? named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

        var language = CultureInfo.CurrentUICulture.Name;
        var fields = new List<FormField>(batch.Count);
        for (var i = 0; i < batch.Count; i++)
        {
            if (targets.Length > 0 && !targets.Contains(batch[i].Get("target").AsString(), StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            fields.Add(Field(batch[i], language));
        }

        return Task.FromResult(new FormCardPayload(sinkId, fields));
    }

    private static FormField Field(TypedDataRow row, string language)
    {
        var target = row.Get("target").AsString();
        var property = row.Get("property").AsString();
        var inputName = row.Get("input").AsString();
        if (!Enum.TryParse<ViewerInputKind>(inputName, ignoreCase: true, out var declared) || !Enum.IsDefined(declared))
        {
            throw new InvalidOperationException(
                $"Setting '{target}.{property}' names input '{inputName}', which no control of the stack draws; known inputs: number, choice, flag.");
        }

        // The stack has no free-text control: a text setting is a choice among the values it declares.
        var input = declared == ViewerInputKind.Text ? ViewerInputKind.Choice : declared;
        var options = row.Get("options").IsNull
            ? []
            : row.Get("options").AsString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (input == ViewerInputKind.Choice && options.Length == 0)
        {
            throw new InvalidOperationException($"Setting '{target}.{property}' offers no values to choose from.");
        }

        return new FormField(
            target,
            property,
            ViewerPropertyLabels.Label(target, property, language),
            input,
            row.Get("value").IsNull ? null : row.Get("value").AsString(),
            row.Get("min").IsNull ? null : row.Get("min").AsInt32(),
            row.Get("max").IsNull ? null : row.Get("max").AsInt32(),
            options);
    }
}
