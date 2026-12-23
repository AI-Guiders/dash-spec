using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class SpecResolverClickGraphTests
{
    [Fact]
    public void A_flow_backed_primary_switch_slot_is_valid_without_a_card_datasource_when_a_click_targets_it()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module section t
              report
              title = "T"
              card total as "Total"
                action flow
                  __diagram__ [click] -> [util_max] card.detail.detail
                end action flow
                diagram number
                  value = a
                end number
                data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              card detail as "Detail"
                diagram ref detail
                  payload util_max util_table
                data flow
                  fixture_src [rows] -> [rows] detail.util_max
                end data flow
              end card
              end report
            end section t
            """);

        var total = document.Cards.Single(card => card.Id == "total").WithDataSource(
            DataSourceDefinitionFactory.Create(DashSpec.Modeling.Parse.DataSource.DataSourceKind.View, "dbo.total"));
        document = document.WithCards([total, document.Cards.Single(card => card.Id == "detail")]);
        var library = SpecLibraryLoader.Parse(["[diagram.util_table]", "kind = \"table\""]);
        var resolved = DashSpec.Execution.Resolution.SpecResolver.Resolve(document, library);

        Assert.Equal(2, resolved.Cards.Count);
    }

    [Fact]
    public void A_flow_backed_primary_switch_slot_without_an_incoming_click_still_requires_a_card_datasource()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module section t
              report
              title = "T"
              card detail as "Detail"
                diagram ref detail
                  payload util_max util_table
                data flow
                  fixture_src [rows] -> [rows] detail.util_max
                end data flow
              end card
              end report
            end section t
            """);

        var library = SpecLibraryLoader.Parse(["[diagram.util_table]", "kind = \"table\""]);
        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            _ = DashSpec.Execution.Resolution.SpecResolver.Resolve(document, library);
        });

        Assert.Contains("Card 'detail' has no datasource", error.Message, StringComparison.Ordinal);
    }
}
