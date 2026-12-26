using System.Data;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Data.Acquisition;
using DashSpec.Abstractions.Query;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// The end of a card's path: the query is compiled, the source returns exactly the columns the query selects,
/// and the reader maps the result by the schema the query carries. The schema names those columns and no
/// others, in the order of the row type: nothing in a result is "absent"
/// (data/types/optional-field-columns).
/// </summary>
public class CardQueryRowSchemaTests
{
    private static DataSourceDefinition Source(string view) =>
        DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, view, rowsType: "FixtureRow");

    private static Dictionary<string, string> Props(params (string Key, string Value)[] pairs) =>
        new(pairs.ToDictionary(p => p.Key, p => p.Value), StringComparer.OrdinalIgnoreCase);

    private static CompiledQuery Compile(DiagramDefinition diagram, GroupByStepSpec? groupByStep = null)
    {
        var card = CardTestData.Create("card", "Card", diagram, Source("demo.v_peak"), [], []);
        return QueryCompiler.Compile(
            card,
            new FilterState(),
            new Dictionary<string, FilterDefinition>(),
            DashSpecTestRowTypes.Catalog,
            groupByStep: groupByStep);
    }

    /// <summary>The source gives back exactly the columns the query asked for, one row.</summary>
    private static TypedRowBatch ReadExactlyWhatTheQuerySelects(CompiledQuery query, params (string Column, Type Type, object Value)[] selected)
    {
        var result = new DataTable();
        var row = new object?[selected.Length];
        for (var i = 0; i < selected.Length; i++)
        {
            result.Columns.Add(selected[i].Column, selected[i].Type);
            row[i] = selected[i].Value;
        }

        result.Rows.Add(row);
        using var reader = result.CreateDataReader();
        return SqlRowMaterializer.ReadAll(reader, 10, query.RowSchema);
    }

    private static void AssertSchemaNames(CompiledQuery query, params string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.OrdinalIgnoreCase), query.RowSchema.Fields.Select(f => f.Name).Order(StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void A_chart_query_schema_names_the_bound_columns_and_no_others()
    {
        var query = Compile(new DiagramDefinition("line", Props(("x", "usage_date"), ("y", "peak_concurrent_proxy")), null));

        AssertSchemaNames(query, "usage_date", "peak_concurrent_proxy");
        Assert.Equal("FixtureRow", query.RowSchema.TypeName);
        var batch = ReadExactlyWhatTheQuerySelects(query, ("peak_concurrent_proxy", typeof(decimal), 7m), ("usage_date", typeof(DateTime), new DateTime(2026, 12, 21)));
        Assert.Equal(7m, Assert.Single(batch.Rows).Get("peak_concurrent_proxy").AsDecimal());
    }

    [Fact]
    public void A_scalar_aggregate_query_schema_names_the_aggregated_column_only()
    {
        var query = Compile(new DiagramDefinition("number", Props(("value", "peak_concurrent_proxy")), null));

        Assert.Contains("SUM(peak_concurrent_proxy) AS peak_concurrent_proxy", query.Sql);
        AssertSchemaNames(query, "peak_concurrent_proxy");
        var batch = ReadExactlyWhatTheQuerySelects(query, ("peak_concurrent_proxy", typeof(decimal), 70m));
        Assert.Equal(70m, Assert.Single(batch.Rows).Get("peak_concurrent_proxy").AsDecimal());
    }

    [Fact]
    public void A_category_aggregate_query_schema_names_the_group_the_measure_and_the_sort_columns()
    {
        var query = Compile(new DiagramDefinition("bar", Props(("x", "app_name"), ("y", "peak_concurrent_proxy"), ("sort", "utilization_pct DESC, app_name")), null));

        Assert.Contains("SUM(peak_concurrent_proxy) AS peak_concurrent_proxy", query.Sql);
        Assert.Contains("MAX(utilization_pct) AS utilization_pct", query.Sql);
        AssertSchemaNames(query, "app_name", "peak_concurrent_proxy", "utilization_pct");
        var batch = ReadExactlyWhatTheQuerySelects(query, ("app_name", typeof(string), "Revit"), ("peak_concurrent_proxy", typeof(decimal), 70m), ("utilization_pct", typeof(decimal), 12.5m));
        Assert.Equal("Revit", Assert.Single(batch.Rows).Get("app_name").AsString());
    }

    [Fact]
    public void A_table_aggregate_query_schema_names_the_group_columns_and_the_measure()
    {
        var query = Compile(new DiagramDefinition("table", Props(("columns", "app_name, peak"), ("value", "peak"), ("aggregate", "sum")), null));

        Assert.Contains("SUM(peak) AS peak", query.Sql);
        AssertSchemaNames(query, "app_name", "peak");
        var batch = ReadExactlyWhatTheQuerySelects(query, ("app_name", typeof(string), "Revit"), ("peak", typeof(decimal), 70m));
        Assert.Equal(70m, Assert.Single(batch.Rows).Get("peak").AsDecimal());
    }

    [Fact]
    public void A_flow_group_by_query_schema_names_the_by_column_and_the_aggregate()
    {
        var query = Compile(new DiagramDefinition("table", Props(("columns", "app_name"), ("aggregate", "count")), null), new GroupByStepSpec("app_name", "count", null));

        Assert.Contains("app_name AS app_name", query.Sql);
        Assert.Contains("COUNT(*) AS value", query.Sql);
        AssertSchemaNames(query, "app_name", "value");
        var batch = ReadExactlyWhatTheQuerySelects(query, ("app_name", typeof(string), "Revit"), ("value", typeof(int), 3));
        Assert.Equal(3m, Assert.Single(batch.Rows).Get("value").AsDecimal());
    }

    [Fact]
    public void A_table_query_schema_names_the_listed_columns()
    {
        var query = Compile(new DiagramDefinition("table", Props(("columns", "app_name, user_sam")), null));

        AssertSchemaNames(query, "app_name", "user_sam");
        var batch = ReadExactlyWhatTheQuerySelects(query, ("app_name", typeof(string), "Revit"), ("user_sam", typeof(string), "u.alice"));
        Assert.Equal("Revit", Assert.Single(batch.Rows).Get("app_name").AsString());
    }

    [Fact]
    public void A_select_star_query_keeps_the_whole_row_type_as_its_schema()
    {
        var query = Compile(new DiagramDefinition("table", Props(), null));

        Assert.StartsWith("SELECT * FROM", query.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(DashSpecTestRowTypes.Catalog.GetRequired("FixtureRow").FieldCount, query.RowSchema.FieldCount);
    }
}
