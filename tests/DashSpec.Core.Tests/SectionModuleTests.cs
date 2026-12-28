using DashSpec.Abstractions.Query;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Parsing;
using Xunit;

namespace DashSpec.Core.Tests;

public class SectionModuleTests
{
    [Fact]
    public void Parse_imported_section_module_ignores_module_shell_filters_when_embedded()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dashspec-section-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            DashSpecTestRowTypes.SeedFixtureTypesDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "extra.ds"),
                """
                module section extra
                namespace Extra
                report
                title = "Extra"
                type ExtraRow
                  optional int n
                end type
                defaults
                  filter.n.limit = 5
                end defaults
                filter n
                  bind top
                  end bind
                  show
                    label = "Top"
                  end show
                end filter
                card x as "X"
                diagram number
                value = n
                end number
                data flow { fixture_src [rows] -> [rows] __diagram__ }
                end card
                end report
                end section
                """);

            var doc = DashSpecTestRowTypes.ParseDashboard("""
                module dashboard t
                  import types from Fixtures.QueryRowTypes
                  import sections from Extra
                  report
                  title = "T"
                  filter app_name
                    bind field
                      column = dbo.apps.name
                    end bind
                    show
                      label = "Apps"
                    end show
                  end filter
                  section overview as "Overview"
                  cards
                  a
                  end cards
                  end section
                  section extra as "Extra"
                  card a as "A"
                  diagram number
                  value = n
                  end number
                  data flow { fixture_src [rows] -> [rows] __diagram__ }
                  end card
                  end report
                end dashboard
                """, dir);

            Assert.Single(doc.Filters, f => f.Name == "app_name");
            Assert.DoesNotContain(doc.Filters, f => f.Name == "n");
            Assert.Equal(2, doc.Cards.Count);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Validate_allows_binding_filter_hosted_on_another_card()
    {
        var doc = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              defaults
                filter.period_start.range = today
              end defaults
              filter period_start
                bind date
                  column = p
                end bind
                show
                  label = "Period"
                  widget = day
                end show
              end filter
              card host as "Host"
              show flow
              period_start -> [toolbar] chrome.card.host
              end show flow
              bind
                period_start
              end bind
              diagram number
              value = n
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              card guest as "Guest"
              wire flow
              host.period_start -> host.chrome.card.guest
              end wire flow
              bind
                period_start
              end bind
              diagram number
              value = n
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """);

        Assert.Equal("host", doc.Cards.Single(c => c.Id == "guest").FilterHostCardId);
        Assert.Equal(["period_start"], doc.Cards.Single(c => c.Id == "guest").HostedFilters?.Value);
    }

    [Fact]
    public void Validate_rejects_binding_filter_without_explicit_host()
    {
        var ex = Assert.Throws<DashSpecParseException>(() => DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              defaults
                filter.period_start.range = today
              end defaults
              filter period_start
                bind date
                  column = p
                end bind
                show
                  label = "Period"
                  widget = day
                end show
              end filter
              card host as "Host"
              show flow
              period_start -> [toolbar] chrome.card.host
              end show flow
              bind
                period_start
              end bind
              diagram number
              value = n
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              card guest as "Guest"
              bind
                period_start
              end bind
              diagram number
              value = n
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """));

        Assert.Contains("filters host", ex.Message);
    }

    [Fact]
    public void Parse_imported_section_module_merges_module_cards()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dashspec-section-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            DashSpecTestRowTypes.SeedFixtureTypesDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "extra.ds"),
                """
                module section extra
                namespace Extra
                report
                title = "Extra"
                type ExtraRow
                  optional int n
                end type
                card x as "X"
                diagram number
                value = n
                end number
                data flow { fixture_src [rows] -> [rows] __diagram__ }
                end card
                end report
                end section
                """);

            var doc = DashSpecTestRowTypes.ParseDashboard("""
                module dashboard t
                  import types from Fixtures.QueryRowTypes
                  import sections from Extra
                  report
                  title = "T"
                  section overview as "Overview"
                  cards
                  a
                  end cards
                  end section
                  section extra as "Extra"
                  card a as "A"
                  diagram number
                  value = n
                  end number
                  data flow { fixture_src [rows] -> [rows] __diagram__ }
                  end card
                  end report
                end dashboard
                """, dir);

            Assert.Equal(2, doc.Cards.Count);
            Assert.Equal("extra", doc.Sections[1].Id);
            Assert.Equal(["x"], doc.Sections[1].CardIds);
            Assert.Equal("extra", doc.Cards.Single(c => c.Id == "x").SectionId);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Parse_section_dashspec_requires_spec_directory()
    {
        var text = DashSpecTestRowTypes.EnsureFixtureRowCatalog("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              report
              title = "T"
              section x dashspec "x.dashspec"
              card a as "A"
              diagram number
              value = n
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """);

        var ex = Assert.Throws<DashSpecParseException>(() => DashSpecParser.Parse(text, specDirectory: null));

        Assert.Contains("specDirectory", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_section_root_standalone_document()
    {
        var doc = DashSpecTestRowTypes.ParseDashboard("""
            module section soak
              connect
              end connect
              report
              title = "Soak title"
              standalone
              defaults
                filter.usage_date.range = -7d..today
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Date"
                end show
              end filter
              toolbar usage_date
              end standalone
              card a as "A"
              bind
                usage_date
              end bind
              diagram number
              value = n
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end section
            """);

        Assert.Equal("soak", doc.Id);
        Assert.Equal("Soak title", doc.Title);
        Assert.Single(doc.Sections);
        Assert.Null(doc.ConnectorId);
        Assert.Single(doc.Cards);
    }

    [Fact]
    public void ReadDashboardHeader_reads_section_root_id()
    {
        const string text = """
            module section analytics_section
              runtime
              manifest = "cfg.toml"
              end runtime
              connect
              end connect
              report
              card a as "A"
              diagram number
              value = x
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end section
            """;

        Assert.Equal(("analytics_section", "analytics_section"), DashSpecParser.ReadDashboardHeader(text));
    }
}