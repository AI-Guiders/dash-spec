using DashSpec.Abstractions.Query;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

public class QueryCompilerTests
{
    [Fact]
    public void Compile_applies_optional_date_and_field_filters()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              defaults
                filter.usage_date.range = -7d..today
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Usage"
                end show
              end filter
              filter app_name
                bind field
                  column = demo.v_daily_active_events.app_name
                end bind
                show
                  label = "App"
                end show
              end filter
              filters dashboard
              usage_date
              app_name
              end dashboard
              card peak as "Peak"
              bind
                usage_date, app_name
              end bind
              diagram line
              x = usage_date
              y = peak_concurrent_proxy
              series = app_name
              end line
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        filters.SetField("app_name", ["Tekla Structures"]);

        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-7d..today", "usage_date"),
            ["app_name"] = FilterTestData.Create(FilterKind.Field, "app_name", null, "demo.v_daily_active_events.app_name"),
        };

        var query = QueryCompiler.Compile(card, filters, index, document);

        Assert.Contains("usage_date >= @usage_date_from", query.Sql);
        Assert.Contains("app_name = @app_name_0", query.Sql);
        Assert.Equal(3, query.Parameters.Count);
    }

    [Fact]
    public void Compile_derived_date_filter_takes_period_bounds_of_its_source()
    {
        // presentation/filter/derive-from-source-grain: the state still carries what the surface wrote when
        // the page was entered (that one day); the scale changed to month on the page. A card bound to the
        // derived filter reads the source filter's period for the grain.
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module section t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "R"
              defaults
                filter.usage_date.range = -7d..today
                filter.period_start.range = today..today
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Дата"
                end show
              end filter
              filter period_start
                bind date
                  column = period_start
                  grain_filter = period_grain
                end bind
                show
                  label = "Период"
                end show
              end filter
              filter period_grain
                bind field
                  column = period_grain
                end bind
                show
                  label = "Масштаб"
                end show
              end filter
              page p
              show flow
                usage_date -> [toolbar] chrome.page.p
              end show flow
              derive usage_date from period_start grain period_grain
              card c as "C"
              diagram number
                value = peak_concurrent_proxy
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              bind
                usage_date
              end bind
              end card
              end page
              end report
            end section
            """);
        var card = document.Cards[0];

        var filters = DashboardBootstrap.CreateInitialFilters(document, new DateOnly(2026, 12, 22));
        filters.SetDate("period_start", new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22));
        filters.SetField("period_grain", ["month"]);
        filters.SetDate("usage_date", new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22));

        var index = document.Filters.ToDictionary(f => f.Name, f => f, StringComparer.OrdinalIgnoreCase);

        var query = QueryCompiler.Compile(card, filters, index, document);

        Assert.Contains("usage_date >= @usage_date_from", query.Sql);
        Assert.Equal(new DateOnly(2026, 12, 1), (DateOnly)query.Parameters.First(p => p.Name == "@usage_date_from").Value!);
        Assert.Equal(new DateOnly(2026, 12, 31), (DateOnly)query.Parameters.First(p => p.Name == "@usage_date_to").Value!);
    }

    [Fact]
    public void Compile_skips_filter_whose_column_is_absent_from_the_row_type()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              defaults
                filter.region.range = -60d..today
              end defaults
              filter region
                bind date
                  column = vendor_region
                end bind
                show
                  label = "Region"
                end show
              end filter
              filters dashboard
              region
              end dashboard
              card list as "List"
              bind
                region
              end bind
              diagram table
              columns = app_name
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var filters = new FilterState();
        filters.SetDate("region", new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 31));

        var index = new Dictionary<string, FilterDefinition>
        {
            ["region"] = FilterTestData.Create(FilterKind.Date, "region", "-60d..today", "vendor_region"),
        };

        var query = QueryCompiler.Compile(card, filters, index, document);

        // The row type (FixtureRow) does not carry vendor_region — the filter does not apply.
        Assert.DoesNotContain("vendor_region", query.Sql);
        Assert.Empty(query.Parameters);
    }

    [Fact]
    public void Compile_applies_a_field_filter_to_an_optional_row_type_column_only_once_a_value_is_selected()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
            report
            title = "T"
            filter user_name
              bind field
                column = demo.v_source.user_sam
              end bind
              show
                label = "User"
              end show
            end filter
            filters dashboard
            user_name
            end dashboard
            card peak as "Peak"
            bind dashboard
            diagram line
            x = usage_date
            y = peak_concurrent_proxy
            end line
            data flow { fixture_src [rows] -> [rows] __diagram__ }
            end card
            end report
        end dashboard
    """); var card = document.Cards[0];

        var index = new Dictionary<string, FilterDefinition>
        {
            ["user_name"] = FilterTestData.Create(FilterKind.Field, "user_name", null, "demo.v_source.user_sam"),
        };

        // The runtime path expands `bind dashboard` into the dashboard filter names before compiling.
        var resolvedCard = card.WithBoundFilters(
            CardBindResolver.Expand(card.BoundFilters, card.LocalFilters, document.DashboardFilters));

        var unselected = QueryCompiler.Compile(resolvedCard, new FilterState(), index, document);
        var selectedFilters = new FilterState();
        selectedFilters.SetField("user_name", ["u1"]);
        var selected = QueryCompiler.Compile(resolvedCard, selectedFilters, index, document);

        // user_sam is optional in the row type: nothing names it until a user is picked, then the
        // clause names it — invalid on a source that does not return the column.
        Assert.Equal(["user_name"], resolvedCard.BoundFilters);
        Assert.DoesNotContain("user_sam", unselected.Sql);
        Assert.Contains("user_sam = @user_name_0", selected.Sql);
    }

    [Fact]
    public void Compile_table_aggregate_sums_measure_grouped_by_remaining_columns()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              card users as "Users"
              diagram table
              columns = user_sam, launches
              sort = launches DESC
              value = launches
              aggregate = sum
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var query = QueryCompiler.Compile(card, new FilterState(), new Dictionary<string, FilterDefinition>(), document);

        Assert.Contains("SUM(launches) AS launches", query.Sql);
        Assert.Contains("GROUP BY user_sam", query.Sql);
        Assert.DoesNotContain("GROUP BY user_sam, launches", query.Sql);
        Assert.Contains("launches DESC", query.Sql);
    }

    [Fact]
    public void Compile_table_without_aggregate_stays_row_level()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              card users as "Users"
              diagram table
              columns = user_sam, launches
              sort = launches DESC
              value = launches
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var query = QueryCompiler.Compile(card, new FilterState(), new Dictionary<string, FilterDefinition>(), document);

        Assert.DoesNotContain("SUM(", query.Sql);
        Assert.DoesNotContain("GROUP BY", query.Sql);
    }

    [Fact]
    public void Compile_overlay_applies_even_without_flow_binding()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              filter app_name
                bind field
                  column = demo.v_daily_active_events.app_name
                end bind
                show
                  label = "App"
                end show
              end filter
              card c as "C"
              diagram table
              columns = app_name, user_sam
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        // The click overlay is the bind's own scope (presentation/filter/click-wiring-ssot): no flow line, no card
        // bind — the overlay must still reach the SQL.
        Assert.DoesNotContain(card.BoundFilters, f => string.Equals(f, "app_name", StringComparison.OrdinalIgnoreCase));

        var filters = new FilterState();
        var index = new Dictionary<string, FilterDefinition>
        {
            ["app_name"] = FilterTestData.Create(FilterKind.Field, "app_name", null, "demo.v_daily_active_events.app_name"),
        };
        var overlay = new CardCellDrillOverlay();
        overlay.SetField("app_name", "AVEVA E3D");

        var query = QueryCompiler.Compile(
            card,
            filters,
            index,
            DashSpecTestRowTypes.Catalog,
            SqlDialect.TSql,
            null,
            cellDrillOverlay: overlay);

        Assert.Contains("app_name = @app_name_0", query.Sql);
    }

    [Fact]
    public void Compile_cell_drill_overlay_overrides_session_filters_for_bound_names()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              defaults
                filter.usage_date.range = -7d..today
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Usage"
                end show
              end filter
              filter app_name
                bind field
                  column = demo.v.app_name
                end bind
                show
                  label = "App"
                end show
              end filter
              filters dashboard
              usage_date
              app_name
              end dashboard
              card peak as "Peak"
              bind
                usage_date, app_name
              end bind
              diagram table
              columns = host_name, user_sam
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        filters.SetField("app_name", ["OtherApp"]);

        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-7d..today", "usage_date"),
            ["app_name"] = FilterTestData.Create(FilterKind.Field, "app_name", null, "demo.v.app_name"),
        };

        var overlay = new CardCellDrillOverlay();
        overlay.SetDate("usage_date", new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 3));
        overlay.SetField("app_name", "Tekla Structures");

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog, SqlDialect.TSql, null, cellDrillOverlay: overlay);

        Assert.Contains("usage_date >= @usage_date_from", query.Sql);
        Assert.Contains("app_name = @app_name_0", query.Sql);
        Assert.Equal(new DateOnly(2026, 6, 3), (DateOnly)query.Parameters.First(p => p.Name == "@usage_date_from").Value!);
        Assert.Equal("Tekla Structures", query.Parameters.First(p => p.Name == "@app_name_0").Value);
    }

    [Fact]
    public void Compile_cell_drill_overlay_applies_bucket_start_utc_field()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""

            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              configuration
              sqldialect = tsql
              end configuration
              report
              title = "T"
              filter bucket
                bind field
                  column = bucket_start_utc
                end bind
                show
                  label = "Bucket"
                end show
              end filter
              filters dashboard
              bucket
              end dashboard
              card c as "C"
              bind
                bucket
              end bind
              diagram table
              columns = user_sam
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var filters = new FilterState();
        var index = new Dictionary<string, FilterDefinition>
        {
            ["bucket"] = FilterTestData.Create(FilterKind.Field, "bucket", null, "bucket_start_utc"),
        };

        var overlay = new CardCellDrillOverlay();
        overlay.SetField("bucket", "2026-06-03T08:05:00");

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog, SqlDialect.TSql, null, cellDrillOverlay: overlay);

        Assert.Contains("bucket_start_utc = @bucket_0", query.Sql);
        Assert.Equal("2026-06-03T08:05:00", query.Parameters.First(p => p.Name == "@bucket_0").Value);
    }

    [Fact]
    public void Compile_sql_datasource_wraps_subquery_and_applies_filters()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""

            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              configuration
              sqldialect = tsql
              end configuration
              report
              title = "T"
              defaults
                filter.usage_date.range = -7d..today
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Дата"
                end show
              end filter
              filters dashboard
              usage_date
              end dashboard
              card top as "Top"
              bind
                usage_date
              end bind
              diagram bar
              x = user_sam
              y = value
              end bar
              data flow { s_wrap [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-7d..today", "usage_date"),
        };

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog, SqlDialect.TSql);

        Assert.Contains("FROM (SELECT user_sam", query.Sql);
        Assert.Contains(") AS _dashspec_q", query.Sql);
        Assert.Contains("DATEADD(day, 1, @usage_date_to)", query.Sql);
    }

    [Fact]
    public void Compile_postgres_dialect_uses_interval_for_date_upper_bound()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""

            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              configuration
              sqldialect = postgres
              end configuration
              report
              title = "T"
              defaults
                filter.usage_date.range = -7d..today
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Дата"
                end show
              end filter
              filters dashboard
              usage_date
              end dashboard
              card a as "A"
              bind
                usage_date
              end bind
              diagram line
              x = usage_date
              y = value
              end line
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", null, "usage_date"),
        };

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog, SqlDialect.Postgres);

        Assert.Contains("INTERVAL '1 day'", query.Sql);
        Assert.DoesNotContain("DATEADD", query.Sql);
    }

    [Fact]
    public void Compile_table_uses_top_limit()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              card events as "Events"
              diagram table
              columns = id, name
              limit = 100
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var query = QueryCompiler.Compile(card, new FilterState(), new Dictionary<string, FilterDefinition>(), DashSpecTestRowTypes.Catalog);

        Assert.StartsWith("SELECT TOP 100", query.Sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compile_postgres_table_uses_trailing_limit()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              configuration
              sqldialect = postgres
              end configuration
              report
              title = "T"
              card events as "Events"
              diagram table
              columns = id, name
              limit = 100
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
"""); var card = document.Cards[0];

        var query = QueryCompiler.Compile(
            card,
            new FilterState(),
            new Dictionary<string, FilterDefinition>(),
            document,
            SqlDialect.Postgres);

        Assert.Contains("LIMIT 100", query.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TOP", query.Sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compile_table_uses_bound_top_filter()
    {
        var doc = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              defaults
                filter.row_limit.limit = 250
              end defaults
              filter row_limit
                bind top
                end bind
                show
                  label = "Limit"
                end show
              end filter
              card events as "Events"
              show flow
              row_limit -> [toolbar] chrome.card.events
              end show flow
              bind
                row_limit
              end bind
              diagram table
              columns = id, name
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""");

        var card = doc.Cards[0];
        var index = DashboardBootstrap.IndexFilters(doc);
        var filters = new FilterState();
        filters.SetTop("row_limit", 75);

        var query = QueryCompiler.Compile(card, filters, index, doc);

        Assert.StartsWith("SELECT TOP 75", query.Sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compile_period_start_with_grain_filter_uses_period_anchor()
    {
        var card = CardTestData.Create(
            "peak",
            "Peak",
            new DiagramDefinition("bar", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["x"] = "app_name",
                ["y"] = "peak_concurrent_proxy",
            }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "demo.v_peak_concurrent_by_period", rowsType: "FixtureRow"),
            ["period_grain", "period_start", "app_name"],
            []);

        var filters = new FilterState();
        filters.SetField("period_grain", ["month"]);
        filters.SetDate("period_start", new DateOnly(2026, 6, 24), new DateOnly(2026, 6, 24));

        var filterIndex = new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["period_grain"] = FilterTestData.Create(FilterKind.Field, "period_grain", "day", "demo.v_peak.period_grain"),
            ["period_start"] = FilterTestData.Create(
                FilterKind.Date,
                "period_start",
                "today..today",
                "period_start",
                grainFilterName: "period_grain"),
            ["app_name"] = FilterTestData.Create(FilterKind.Field, "app_name", null, "demo.v_peak.app_name"),
        };

        var query = QueryCompiler.Compile(card, filters, filterIndex, DashSpecTestRowTypes.Catalog);

        Assert.Contains("period_start = @period_start_anchor", query.Sql);
        Assert.Contains("period_grain = @period_grain_0", query.Sql);
        Assert.Equal(new DateOnly(2026, 6, 1), query.Parameters.Single(p => p.Name == "@period_start_anchor").Value);
    }


    [Fact]
    public void Compile_bound_top_filter_does_not_add_where_clause()
    {
        var doc = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "T"
              defaults
                filter.usage_date.range = -7d..today
                filter.row_limit.limit = 100
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Дата"
                end show
              end filter
              filter row_limit
                bind top
                end bind
                show
                  label = "Limit"
                end show
              end filter
              filters dashboard
              usage_date
              end dashboard
              card events as "Events"
              show flow
              row_limit -> [toolbar] chrome.card.events
              end show flow
              bind
                usage_date, row_limit
              end bind
              diagram table
              columns = id, name
              end table
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
""");

        var card = doc.Cards[0];
        var index = DashboardBootstrap.IndexFilters(doc);
        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        filters.SetTop("row_limit", 50);

        var query = QueryCompiler.Compile(card, filters, index, doc);

        Assert.Contains("usage_date >= @usage_date_from", query.Sql);
        Assert.DoesNotContain("row_limit", query.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("SELECT TOP 50", query.Sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compile_bar_applies_bound_top_filter_with_sort()
    {
        var card = CardTestData.Create(
            "over",
            "Over",
            new DiagramDefinition("bar", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["category"] = "app_name",
                ["value"] = "peak_concurrent_proxy",
                ["reference"] = "purchased_seats",
                ["sort"] = "utilization_pct DESC, app_name",
            }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "demo.v_peak_over_limit", rowsType: "FixtureRow"),
            ["chart_top"],
            []);

        var filters = new FilterState();
        filters.SetTop("chart_top", 15);

        var filterIndex = new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["chart_top"] = FilterTestData.Create(FilterKind.Top, "chart_top", "10", null, maxValue: 50),
        };

        var query = QueryCompiler.Compile(card, filters, filterIndex, DashSpecTestRowTypes.Catalog);

        Assert.StartsWith("SELECT TOP 15", query.Sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ORDER BY utilization_pct DESC, app_name", query.Sql);
        Assert.Contains("SUM(peak_concurrent_proxy) AS peak_concurrent_proxy", query.Sql);
        Assert.Contains("MAX(purchased_seats) AS purchased_seats", query.Sql);
        Assert.Contains("MAX(utilization_pct) AS utilization_pct", query.Sql);
        Assert.Contains("GROUP BY app_name", query.Sql);
    }

    [Fact]
    public void Compile_donut_sums_measure_by_category_after_filters()
    {
        var card = CardTestData.Create(
            "by_form",
            "Form",
            new DiagramDefinition("donut", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["category"] = "form",
                ["value"] = "launch_count",
                ["sort"] = "launch_count DESC, form",
            }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "product.v_usage_by_form", rowsType: "FixtureRow"),
            ["usage_date"],
            []);

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 7, 7), new DateOnly(2026, 8, 6));
        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-30d..today", "usage_date"),
        };

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog, SqlDialect.TSql);

        Assert.Contains("SUM(launch_count) AS launch_count", query.Sql);
        Assert.Contains("GROUP BY form", query.Sql);
        Assert.Contains("usage_date >= @usage_date_from", query.Sql);
        Assert.Contains("ORDER BY launch_count DESC, form", query.Sql);
        Assert.DoesNotContain("SUM(form)", query.Sql);
    }

    [Fact]
    public void Compile_number_defaults_to_sum_over_filtered_rows()
    {
        var card = CardTestData.Create(
            "dau_total",
            "DAU",
            new DiagramDefinition("number", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["value"] = "distinct_users",
            }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "demo.v_daily_active_events", rowsType: "FixtureRow"),
            ["usage_date"],
            []);

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-7d..today", "usage_date"),
        };

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog);

        Assert.Contains("SUM(distinct_users) AS distinct_users", query.Sql);
        Assert.Contains("usage_date >= @usage_date_from", query.Sql);
        Assert.DoesNotContain("GROUP BY", query.Sql);
    }

    [Fact]
    public void Compile_number_max_aggregate_without_group_by()
    {
        var card = CardTestData.Create(
            "peak",
            "Peak",
            new DiagramDefinition("number", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["value"] = "peak_concurrent_proxy",
                ["aggregate"] = "max",
            }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "demo.v_daily_peak_concurrent_proxy", rowsType: "FixtureRow"),
            ["usage_date", "app_name"],
            []);

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        filters.SetField("app_name", ["Tekla Structures"]);
        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-7d..today", "usage_date"),
            ["app_name"] = FilterTestData.Create(FilterKind.Field, "app_name", null, "demo.v_daily_peak_concurrent_proxy.app_name"),
        };

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog);

        Assert.Contains("MAX(peak_concurrent_proxy) AS peak_concurrent_proxy", query.Sql);
        Assert.Contains("app_name = @app_name_0", query.Sql);
        Assert.DoesNotContain("GROUP BY", query.Sql);
    }

    [Fact]
    public void Compile_number_aggregate_none_keeps_row_select()
    {
        var card = CardTestData.Create(
            "single",
            "Single",
            new DiagramDefinition("number", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["value"] = "kpi",
                ["aggregate"] = "none",
            }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "demo.v_kpi", rowsType: "FixtureRow"),
            [],
            []);

        var query = QueryCompiler.Compile(card, new FilterState(), new Dictionary<string, FilterDefinition>(), DashSpecTestRowTypes.Catalog);

        Assert.Contains("SELECT kpi FROM demo.v_kpi", query.Sql);
        Assert.DoesNotContain("SUM(", query.Sql);
        Assert.DoesNotContain("MAX(", query.Sql);
    }

    [Fact]
    public void Compile_working_time_basis_appends_work_window_predicate()
    {
        var card = CardTestData.Create(
            "peak",
            "Peak",
            new DiagramDefinition(
                "line",
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["x"] = "usage_date",
                    ["y"] = "peak_concurrent_proxy",
                }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "demo.v_peak", rowsType: "FixtureRow"),
            ["usage_date"],
            []);

        var policy = new ReportTimePolicy
        {
            Basis = ReportTimeBasis.Working,
            Apply = ReportTimeApply.Clip,
            WorkTimeColumn = Microsoft.FSharp.Core.FSharpOption<string>.Some("bucket_start_utc"),
            WorkCalendar = Microsoft.FSharp.Core.FSharpOption<WorkCalendarDefinition>.Some(
                new WorkCalendarDefinition
                {
                    TimeZoneId = Microsoft.FSharp.Core.FSharpOption<string>.Some("Russian Standard Time"),
                    StartTime = Microsoft.FSharp.Core.FSharpOption<string>.Some("09:00"),
                    EndTime = Microsoft.FSharp.Core.FSharpOption<string>.Some("18:00"),
                    WorkDays = Microsoft.FSharp.Core.FSharpOption<string>.Some("mon,tue,wed,thu,fri"),
                }),
        };

        var filters = new FilterState();
        filters.SetDate("usage_date", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 7));
        var index = new Dictionary<string, FilterDefinition>
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-7d..today", "usage_date"),
        };

        var query = QueryCompiler.Compile(card, filters, index, DashSpecTestRowTypes.Catalog, SqlDialect.TSql, reportTimePolicy: policy);

        Assert.Contains("bucket_start_utc AT TIME ZONE 'UTC'", query.Sql);
        Assert.Contains("AT TIME ZONE 'Russian Standard Time'", query.Sql);
        Assert.Contains("CAST(", query.Sql);
        Assert.Contains("09:00:00", query.Sql);
    }

    [Fact]
    public void Parse_configuration_reads_time_basis_and_work_column()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              configuration
                time_basis = working
                work_time_column = bucket_start_utc
              end configuration
              report
              title = "T"
              card c as "C"
              diagram number
              value = kpi
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """);

        Assert.NotNull(document.TimePolicy);
        Assert.Equal(ReportTimeBasis.Working, document.TimePolicy!.Value.Basis);
        Assert.Equal("bucket_start_utc", document.TimePolicy!.Value.WorkTimeColumn?.Value);
    }

    [Fact]
    public void Parse_section_configuration_accepts_work_time_column()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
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
            """);

        Assert.Equal("bucket_start_utc", document.TimePolicy!.Value.WorkTimeColumn?.Value);
    }
}
