using Xunit;

using DashSpec.Execution.Runtime;

using DashSpec.Compiler.Contract;

namespace DashSpec.Core.Tests;

/// <summary>
/// Regression for compiler/resolution/report-time-basis-and-work-calendar: <c>work_time_column</c> and siblings in <c>configuration</c>.
/// </summary>
public sealed class ReportTimeConfigurationRegressionTests
{
    /// <summary>Minimal module section reproduction: no demo sample sets <c>work_time_column</c> any more.</summary>
    private const string EmbeddedOverviewConfigurationSection = """
        module section overview
          configuration
            sqldialect = tsql
            work_time_column = bucket_start_utc
          end configuration
          report
          title = "Overview"
          card c as "C"
          diagram number
          value = kpi
          end number
          data flow { fixture_src [rows] -> [rows] __diagram__ }
          end card
          end report
        end section
        """;

    private static DashSpecParseOptions SectionParseOptions { get; } = new()
    {
        MergeReferencedSectionModules = false,
    };

    [Fact]
    public void Document_parser_maps_work_time_column_from_configuration()
    {
        var document = DashSpecTestRowTypes.ParseDashboard(EmbeddedOverviewConfigurationSection, specDirectory: null, SectionParseOptions);

        Assert.NotNull(document.TimePolicy);
        Assert.Equal(ReportTimeBasis.Calendar, document.TimePolicy!.Value.Basis);
        Assert.Equal("bucket_start_utc", document.TimePolicy!.Value.WorkTimeColumn?.Value);
    }
}
