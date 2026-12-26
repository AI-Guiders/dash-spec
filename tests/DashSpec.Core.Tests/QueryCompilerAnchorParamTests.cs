using DashSpec.Abstractions.Data.Acquisition;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime;
using DashSpecParser = DashSpec.Execution.Parsing.DashSpecParser;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// Расшифровка-переключатель «Сводки» привязывает usage_date (производный от period_start) и сам
/// period_start: обе дороги строят одинаковый якорный предикат period_start = @period_start_anchor.
/// Повторное объявление параметра SQL Server отклоняет («has already been declared») — объявление
/// в батче одно, предикат остаётся в обеих дорогах.
/// </summary>
public class QueryCompilerAnchorParamTests
{
    private static RowTypeCatalog DrillCatalog() => RowTypeCatalog.FromDocument(
        DashSpecParser.Parse(
            """
            module dashboard t
              report
              title = "T"
              type DrillRow
                optional date period_start
                optional string period_grain
                optional string user_sam
              end type
              end report
            end dashboard
            """));

    private static Dictionary<string, string> Props(params (string Key, string Value)[] pairs) =>
        new(pairs.ToDictionary(p => p.Key, p => p.Value), StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void A_derived_usage_date_and_its_own_period_start_declare_one_anchor()
    {
        var definitions = new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", columnReference: "usage_date"),
            ["period_start"] = FilterTestData.Create(FilterKind.Date, "period_start", columnReference: "period_start", grainFilterName: "period_grain"),
            ["period_grain"] = FilterTestData.Create(FilterKind.Field, "period_grain", columnReference: "period_grain"),
        };
        var derives = new FilterDeriveRules(
            new Dictionary<string, IReadOnlyDictionary<string, DashSpec.Modeling.Parse.Card.FilterDeriveDefinition>>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, DashSpec.Modeling.Parse.Card.FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["usage_date"] = new() { TargetFilter = "usage_date", SourceFilter = "period_start" },
            });
        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        filters.SetDate("period_start", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        filters.SetField("period_grain", ["month"]);

        var diagram = new DiagramDefinition("table", Props(("columns", "user_sam")), null);
        var card = CardTestData.Create(
            "exec_drill",
            "Расшифровка",
            diagram,
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "demo.v_people", rowsType: "DrillRow"),
            BoundFilters: ["usage_date", "period_start", "period_grain"]);

        var query = QueryCompiler.Compile(
            card,
            filters,
            definitions,
            DrillCatalog(),
            SqlDialectResolver.Resolve(SqlDialect.TSql),
            filterDerives: derives);

        Assert.Contains("period_start = @period_start_anchor", query.Sql, StringComparison.Ordinal);
        Assert.Equal(1, query.Parameters.Count(p => p.Name == "@period_start_anchor"));
    }
}
