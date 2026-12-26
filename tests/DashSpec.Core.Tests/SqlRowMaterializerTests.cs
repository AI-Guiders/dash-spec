using System.Data;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Data.Acquisition;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>data/types/optional-field-columns: optional says the value may be null. Every column the row type
/// names must be in the result, optional or not; a null value is an empty cell, optional or not.</summary>
public class SqlRowMaterializerTests
{
    private static readonly RowTypeSchema PeakByCategoryRow = new(
        "PeakByCategoryRow",
        [
            new RowFieldSchema("day", DashPrimitiveKind.Date, IsOptional: true),
            new RowFieldSchema("category", DashPrimitiveKind.String),
            new RowFieldSchema("peak", DashPrimitiveKind.Decimal, IsOptional: true),
        ]);

    /// <summary>The result names its columns in another order than the type names its fields.</summary>
    private static DataTableReader ResultWithAllColumns(params object?[] row)
    {
        var table = new DataTable();
        table.Columns.Add("category", typeof(string));
        table.Columns.Add("peak", typeof(decimal));
        table.Columns.Add("day", typeof(DateTime));
        if (row.Length > 0)
        {
            table.Rows.Add(row);
        }

        return table.CreateDataReader();
    }

    private static DataTableReader ResultWithout(string absentColumn)
    {
        var table = new DataTable();
        foreach (var (name, type) in new[]
                 {
                     ("day", typeof(DateTime)),
                     ("category", typeof(string)),
                     ("peak", typeof(decimal)),
                 })
        {
            if (name != absentColumn)
            {
                table.Columns.Add(name, type);
            }
        }

        return table.CreateDataReader();
    }

    [Fact]
    public void ResolveColumnOrdinals_maps_every_field_when_all_columns_are_present()
    {
        using var reader = ResultWithAllColumns("DESIGN", 7m, new DateTime(2026, 12, 21));

        var ordinals = SqlRowMaterializer.ResolveColumnOrdinals(reader, PeakByCategoryRow);

        Assert.Equal(2, ordinals[0]);
        Assert.Equal(0, ordinals[1]);
        Assert.Equal(1, ordinals[2]);
    }

    [Theory]
    [InlineData("day")] // optional
    [InlineData("category")] // required
    [InlineData("peak")] // optional
    public void ReadAll_rejects_a_column_the_type_names_and_the_result_lacks(string absentColumn)
    {
        using var reader = ResultWithout(absentColumn);

        var error = Assert.Throws<InvalidOperationException>(
            () => SqlRowMaterializer.ReadAll(reader, 10, PeakByCategoryRow));

        Assert.Contains($"missing column '{absentColumn}'", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("row type 'PeakByCategoryRow'", error.Message);
    }

    [Fact]
    public void ReadAll_reads_a_null_value_as_an_empty_cell_for_optional_and_required_fields()
    {
        using var reader = ResultWithAllColumns(DBNull.Value, DBNull.Value, DBNull.Value);

        var batch = SqlRowMaterializer.ReadAll(reader, 10, PeakByCategoryRow);

        var row = Assert.Single(batch.Rows);
        Assert.True(row.Get("day").IsNull);
        Assert.True(row.Get("category").IsNull);
        Assert.True(row.Get("peak").IsNull);
    }
}
