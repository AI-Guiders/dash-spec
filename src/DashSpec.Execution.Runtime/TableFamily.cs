using DashSpec.Abstractions.Data;

namespace DashSpec.Execution.Runtime;

/// <summary>Payload of the table family: the typed dataset and how the card presents it.</summary>
public sealed record TableCardPayload(TablePayload Table, TablePresentation Presentation);

/// <summary>The table family, declared through the same registry as any family.</summary>
public static class TableFamily
{
    public static FamilyKey<TableCardPayload> Key { get; } = new(DataFamilyIds.Table);

    internal static void Register() =>
        DataFamilyBuilders.Declare(DataFamilyIds.Table, BuildAsync, Skeleton);

    private static Task<TableCardPayload> BuildAsync(FamilyBuildContext context)
    {
        var card = context.Card;
        var rowsType = string.IsNullOrWhiteSpace(card.DataSource.RowsType) ? null : card.DataSource.RowsType;
        return Task.FromResult(new TableCardPayload(
            ChartDataBuilder.BuildTable(context.Rows, card.Diagram, rowsType),
            TablePresentation.Resolve(card, context.Library)));
    }

    private static TableCardPayload Skeleton(CardDefinition card, SpecLibrary? library) =>
        new(new TablePayload([], []), TablePresentation.Resolve(card, library));
}
