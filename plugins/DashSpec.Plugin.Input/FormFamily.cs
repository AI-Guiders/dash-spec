using System.Globalization;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse;
using DashSpec.Modeling.Parse.Diagram;
using DashSpec.Viz;
using Microsoft.FSharp.Collections;

namespace DashSpec.Plugin.Input;

/// <summary>
/// One setting of a form as the viewer edits it. <see cref="Targets"/> are the diagram kinds it sets together —
/// more than one when the card names kinds that share the setting (pie, donut).
/// </summary>
public sealed record FormField(
    IReadOnlyList<string> Targets,
    string Property,
    string Label,
    ViewerInputKind Input,
    string? Value,
    int? Min,
    int? Max,
    IReadOnlyList<StackChoice> Options,
    string? Unit = null,
    string? Placeholder = null)
{
    /// <summary>The setting's handle for tests and the DOM: its kinds and its property.</summary>
    public string Key => string.Join("-", Targets);
}

/// <summary>Payload of the form family: the settings a data sink holds, and the sink they come from.</summary>
/// <summary>How a form lays its settings out: a caption beside each control, or each control carrying its own caption.</summary>
public enum FormShape
{
    Table,
    List,
}

public sealed record FormCardPayload(string SinkId, IReadOnlyList<FormField> Fields, FormShape Shape = FormShape.Table);

/// <summary>
/// The form family (plugins/input/input-module). Its rows come from a data sink: one row is one setting of one
/// diagram kind (<c>target</c>, <c>property</c>); the label is the module-texts entry of the setting.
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
        // target: the diagram kinds the form shows — a list in brackets; kinds that share a setting get one control.
        DataFamilyRegistry.declare(new DataFamilyDescriptor(
            Id,
            FSharpList<PropertySchemas.PropertySpec>.Cons(
                new PropertySchemas.PropertySpec("target", PropertySchemas.PropertyValueType.BracketList),
                FSharpList<PropertySchemas.PropertySpec>.Cons(
                    new PropertySchemas.PropertySpec("shape", PropertySchemas.PropertyValueType.Scalar),
                    FSharpList<PropertySchemas.PropertySpec>.Empty)),
            false,
            true));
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

        // The card names the diagram kinds it shows (target = bar, or pie, donut for kinds adjusted together);
        // none means every kind the sink holds.
        var wanted = context.Card.Diagram.Properties.TryGetValue("target", out var named)
            ? new HashSet<string>(
                named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                StringComparer.OrdinalIgnoreCase)
            : [];

        var language = CultureInfo.CurrentUICulture.Name;
        var fields = new Dictionary<string, FormField>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < batch.Count; i++)
        {
            var target = batch[i].Get("target").AsString();
            if (wanted.Count > 0 && !wanted.Contains(target))
            {
                continue;
            }

            var row = Field(batch[i], language);
            if (fields.TryGetValue(row.Property, out var seen))
            {
                // Kinds that share a setting get one control: it shows the first saved value and sets them all.
                fields[row.Property] = seen with { Targets = [.. seen.Targets, target], Value = seen.Value ?? row.Value };
            }
            else
            {
                fields[row.Property] = row;
            }
        }

        var shape = context.Card.Diagram.Properties.TryGetValue("shape", out var shapeWord) ? shapeWord.Trim().ToLowerInvariant() : "table";
        return Task.FromResult(new FormCardPayload(sinkId, [.. fields.Values], shape switch
        {
            "table" => FormShape.Table,
            "list" => FormShape.List,
            _ => throw new InvalidOperationException($"Form shape '{shape}' is not known; use table or list."),
        }));
    }

    private static FormField Field(TypedDataRow row, string language)
    {
        var target = row.Get("target").AsString();
        var property = row.Get("property").AsString();
        var inputName = row.Get("input").AsString();
        var resolved = DashSpec.Modeling.Parse.Diagram.DiagramKindRegistry.tryResolve(target);
        var family = resolved.Item1 ? resolved.Item2.DataFamily : target;
        var labelKind = target;
        if (SlotRoleTargets.TryRole(target, out var role))
        {
            labelKind = role;
            family = SlotRoleTargets.Family;
        }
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
            [target],
            property,
            ViewerPropertyLabels.LabelFor(labelKind, family, property, language),
            input,
            row.Get("value").IsNull ? null : row.Get("value").AsString(),
            row.Get("min").IsNull ? null : row.Get("min").AsInt32(),
            row.Get("max").IsNull ? null : row.Get("max").AsInt32(),
            [.. options.Select(value => new StackChoice(
                value,
                ViewerPropertyLabels.TryOptionLabel(labelKind, family, property, value, language) ?? value))],
            ViewerPropertyLabels.TryUnit(labelKind, family, property, language),
            ViewerPropertyLabels.TryPlaceholder(labelKind, family, property, language));
    }
}
