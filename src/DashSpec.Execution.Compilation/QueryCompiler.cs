using System.Text;
using DashSpec.Abstractions.Data;

using DashSpec.Abstractions.Query;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Compilation.Dialects;

using DashSpec.Execution.Parsing;

namespace DashSpec.Execution.Compilation;

public static class QueryCompiler
{
    public static CompiledQuery Compile(
        CardDefinition card,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterDefinitions,
        RowTypeCatalog rowTypes,
        SqlDialect? sqlDialect = null,
        string? specDirectory = null,
        CardCellDrillOverlay? cellDrillOverlay = null,
        ReportTimePolicy? reportTimePolicy = null,
        GroupByStepSpec? groupByStep = null,
        OrderByStepSpec? orderByStep = null) =>
        Compile(card, filters, filterDefinitions, rowTypes, SqlDialectResolver.Resolve(sqlDialect ?? SqlDialect.TSql), specDirectory, cellDrillOverlay, reportTimePolicy, groupByStep: groupByStep, orderByStep: orderByStep);

    public static CompiledQuery Compile(
        CardDefinition card,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterDefinitions,
        DashboardDocument document,
        SqlDialect? sqlDialect = null,
        string? specDirectory = null,
        CardCellDrillOverlay? cellDrillOverlay = null,
        ReportTimePolicy? reportTimePolicy = null,
        GroupByStepSpec? groupByStep = null,
        OrderByStepSpec? orderByStep = null)
    {
        var flowPath = ResolveFlowPath(document, card);
        var effectiveGroupBy = groupByStep ?? ResolveGroupBy(card, flowPath);
        var effectiveOrderBy = orderByStep ?? OrderByStepSpec.Find(flowPath);
        var rowTypes = RowTypeCatalog.FromDocument(document);
        var filterSchema = !string.IsNullOrWhiteSpace(flowPath?.Source.OutputRowType)
            ? rowTypes.GetRequired(flowPath.Source.OutputRowType)
            : null;
        return Compile(
            card,
            filters,
            filterDefinitions,
            rowTypes,
            SqlDialectResolver.Resolve(sqlDialect ?? SqlDialect.TSql),
            specDirectory,
            cellDrillOverlay,
            reportTimePolicy,
            ResolveFilterDerives(document),
            effectiveGroupBy,
            effectiveOrderBy,
            filterSchema);
    }

    private static DataFlowExecutionPath? ResolveFlowPath(DashboardDocument document, CardDefinition card)
    {
        if (document.DataFlow is null || card.FlowInput?.Value is null)
        {
            return null;
        }

        try
        {
            return FlowCardExecution.ResolvePath(document, card.FlowInput.Value);
        }
        catch (DashSpecParseException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>A card reading a managed view already has its summarize step
    /// baked into the physical view; only raw/unmanaged sources push GROUP BY at query time.</summary>
    private static GroupByStepSpec? ResolveGroupBy(CardDefinition card, DataFlowExecutionPath? flowPath) =>
        card.DataSource.Value.StartsWith("dashspec_", StringComparison.OrdinalIgnoreCase)
            ? null
            : GroupByStepSpec.Find(flowPath);

    public static CompiledQuery Compile(
        CardDefinition card,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterDefinitions,
        RowTypeCatalog rowTypes,
        ISqlDialectBackend dialect,
        string? specDirectory = null,
        CardCellDrillOverlay? cellDrillOverlay = null,
        ReportTimePolicy? reportTimePolicy = null,
        FilterDeriveRules? filterDerives = null,
        GroupByStepSpec? groupByStep = null,
        OrderByStepSpec? orderByStep = null,
        RowTypeSchema? filterRowSchema = null)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(filters);
        ArgumentNullException.ThrowIfNull(filterDefinitions);
        ArgumentNullException.ThrowIfNull(rowTypes);
        ArgumentNullException.ThrowIfNull(dialect);

        var rowSchema = rowTypes.GetRequired(card.DataSource.RowsType);
        var dateTimeFrame = string.IsNullOrWhiteSpace(card.DataSource.TimeZone) ? null : card.DataSource.TimeZone;

        var fromClause = card.DataSource.Kind switch
        {
            DataSourceKind.View => card.DataSource.Value,
            DataSourceKind.Sql => WrapSqlDataSource(
                SqlDataSourceResolver.ResolveSqlBody(card.DataSource, specDirectory)),
            DataSourceKind.Xlsx => BuildXlsxOpenRowSet(card.DataSource, specDirectory, dialect),
            DataSourceKind.Sink => throw new InvalidOperationException(
                $"Card '{card.Id}' reads the data sink '{card.DataSource.Value}': a sink has no SQL; read it through CardRowReader."),
            _ => throw new ArgumentOutOfRangeException(nameof(card)),
        };

        var parameters = new List<QueryParameter>();
        var whereBuilder = new StringBuilder("WHERE 1=1");
        AppendBoundFilters(whereBuilder, card, filters, filterDefinitions, parameters, dialect, cellDrillOverlay, filterRowSchema ?? rowSchema, filterDerives);
        AppendWorkWindowClip(whereBuilder, reportTimePolicy, dialect);

        var tableLimit = DiagramKindRegistry.SupportsTopLimit(card.Diagram.Kind)
            ? ResolveTableLimit(card, filters, filterDefinitions)
            : 0;

        // data/transform/group-by-branch: a group_by step of the slot's flow path compiles into the query —
        // SELECT by, AGG(value) … GROUP BY by. The step itself is a batch no-op: the
        // rows arrive already grouped. Diagram aggregate branches never mix with it.
        if (groupByStep is not null)
        {
            var groupedSelect = AppendOrderByAggregates(groupByStep.SelectList, card.Diagram, groupByStep.GroupByClause);
            return new CompiledQuery(
                BuildSelectSql(
                    groupedSelect,
                    fromClause,
                    whereBuilder.ToString(),
                    groupByStep.GroupByClause,
                    ResolveQueryOrder(card, orderByStep, dialect),
                    tableLimit,
                    dialect),
                parameters,
                ResultSchema(groupedSelect, rowSchema),
                dateTimeFrame);
        }

        if (TryBuildScalarAggregateSelect(card.Diagram, out var scalarSelect))
        {
            return new CompiledQuery(
                BuildSelectSql(
                    scalarSelect,
                    fromClause,
                    whereBuilder.ToString(),
                    groupBy: null,
                    orderBy: string.Empty,
                    tableLimit,
                    dialect),
                parameters,
                ResultSchema(scalarSelect, rowSchema),
                dateTimeFrame);
        }

        if (TryBuildCategoryAggregateSelect(card.Diagram, out var aggregateSelect, out var groupBy))
        {
            aggregateSelect = AppendOrderByAggregates(aggregateSelect, card.Diagram, groupBy);
            return new CompiledQuery(
                BuildSelectSql(
                    aggregateSelect,
                    fromClause,
                    whereBuilder.ToString(),
                    groupBy,
                    ResolveQueryOrder(card, orderByStep, dialect),
                    tableLimit,
                    dialect),
                parameters,
                ResultSchema(aggregateSelect, rowSchema),
                dateTimeFrame);
        }

        if (TryBuildTableAggregateSelect(card.Diagram, out var tableSelect, out var tableGroupBy))
        {
            tableSelect = AppendOrderByAggregates(tableSelect, card.Diagram, tableGroupBy);
            return new CompiledQuery(
                BuildSelectSql(
                    tableSelect,
                    fromClause,
                    whereBuilder.ToString(),
                    tableGroupBy,
                    ResolveQueryOrder(card, orderByStep, dialect),
                    tableLimit,
                    dialect),
                parameters,
                ResultSchema(tableSelect, rowSchema),
                dateTimeFrame);
        }

        var selectColumns = ResolveSelectColumns(card, rowSchema, filterDefinitions);
        return new CompiledQuery(
            BuildSelectSql(
                selectColumns,
                fromClause,
                whereBuilder.ToString(),
                groupBy: null,
                ResolveQueryOrder(card, orderByStep, dialect),
                tableLimit,
                dialect),
            parameters,
            ResultSchema(selectColumns, rowSchema),
            dateTimeFrame);
    }

    /// <summary>
    /// The schema a query is read with names the row type's fields its select list returns, in the type's
    /// order. <c>*</c> returns every column of the source, so its schema is the whole row type. The reader
    /// requires each of these columns: there is no column that may be absent from a result
    /// (data/types/optional-field-columns). A select list part that names no field of the type keeps the
    /// whole row type, so the reader reports the mismatch instead of the card reading empty cells.
    /// </summary>
    private static RowTypeSchema ResultSchema(string selectList, RowTypeSchema rowSchema)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in selectList.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "*")
            {
                return rowSchema;
            }

            var asIndex = part.LastIndexOf(" AS ", StringComparison.OrdinalIgnoreCase);
            var name = asIndex >= 0 ? part[(asIndex + 4)..].Trim() : part;
            if (!IsSimpleSqlIdent(name) || !rowSchema.FieldOrdinals.ContainsKey(name))
            {
                return rowSchema;
            }

            names.Add(name);
        }

        var fields = rowSchema.Fields.Where(field => names.Contains(field.Name)).ToList();
        return fields.Count == rowSchema.FieldCount ? rowSchema : new RowTypeSchema(rowSchema.TypeName, fields);
    }

    /// <summary>
    /// Compiles a lightweight distinct domain query (`SELECT DISTINCT col AS col`) for a card-scoped
    /// field filter over the card's own data source and active period/sibling filters (excluding
    /// <paramref name="targetFieldFilterName"/> itself so selecting one item does not hide its siblings).
    /// </summary>
    public static CompiledQuery? TryCompileCardFieldDomainQuery(
        CardDefinition card,
        string targetFieldFilterName,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterDefinitions,
        DashboardDocument document,
        SqlDialect? sqlDialect = null,
        string? specDirectory = null,
        ReportTimePolicy? reportTimePolicy = null)
    {
        if (!filterDefinitions.TryGetValue(targetFieldFilterName, out var targetDef) ||
            targetDef.Kind is not FilterKind.Field ||
            card.DataSource.Kind == DataSourceKind.Sink)
        {
            return null;
        }

        var rowTypes = RowTypeCatalog.FromDocument(document);
        var rowSchema = rowTypes.GetRequired(card.DataSource.RowsType);
        var column = ResolveColumnName(targetDef.ColumnReference?.Value, targetDef.Name);
        if (!SchemaContainsColumn(rowSchema, column))
        {
            return null;
        }

        var fieldSchema = rowSchema.Fields.First(f =>
            string.Equals(f.Name, column, StringComparison.OrdinalIgnoreCase));
        var singleFieldSchema = new RowTypeSchema($"{card.DataSource.RowsType}__{column}", [fieldSchema]);

        var dialect = SqlDialectResolver.Resolve(sqlDialect ?? SqlDialect.TSql);
        var dateTimeFrame = string.IsNullOrWhiteSpace(card.DataSource.TimeZone) ? null : card.DataSource.TimeZone;
        var fromClause = card.DataSource.Kind switch
        {
            DataSourceKind.View => card.DataSource.Value,
            DataSourceKind.Sql => WrapSqlDataSource(
                SqlDataSourceResolver.ResolveSqlBody(card.DataSource, specDirectory)),
            DataSourceKind.Xlsx => BuildXlsxOpenRowSet(card.DataSource, specDirectory, dialect),
            _ => throw new ArgumentOutOfRangeException(nameof(card)),
        };

        var filtersWithoutTarget = filters.Clone();
        filtersWithoutTarget.SetField(targetFieldFilterName, []);

        var parameters = new List<QueryParameter>();
        var whereBuilder = new StringBuilder($"WHERE {column} IS NOT NULL");
        AppendBoundFilters(
            whereBuilder,
            card,
            filtersWithoutTarget,
            filterDefinitions,
            parameters,
            dialect,
            cellDrillOverlay: null,
            rowSchema,
            ResolveFilterDerives(document));
        AppendWorkWindowClip(whereBuilder, reportTimePolicy, dialect);

        var sql = BuildSelectSql(
            $"DISTINCT {column} AS {column}",
            fromClause,
            whereBuilder.ToString(),
            groupBy: null,
            orderBy: $"ORDER BY {column}",
            tableLimit: 0,
            dialect);

        return new CompiledQuery(sql, parameters, singleFieldSchema, dateTimeFrame);
    }

    private static string BuildSelectSql(
        string selectList,
        string fromClause,
        string whereClause,
        string? groupBy,
        string orderBy,
        int tableLimit,
        ISqlDialectBackend dialect)
    {
        var sql = new StringBuilder();
        dialect.AppendSelect(
            sql,
            new SqlSelectParts(selectList, fromClause, whereClause, groupBy, orderBy, tableLimit));
        return sql.ToString();
    }

    /// <summary>
    /// Tables with an explicit measure (<c>value</c>) and <c>aggregate</c>: filter first, then
    /// <c>SUM(value) GROUP BY</c> the remaining columns, so period-grain views roll up over
    /// the bound period (one row per group — e.g. per user over the whole date range).
    /// </summary>
    private static bool TryBuildTableAggregateSelect(
        DiagramDefinition diagram,
        out string selectList,
        out string groupBy)
    {
        selectList = string.Empty;
        groupBy = string.Empty;

        if (!string.Equals(diagram.Kind, "table", StringComparison.OrdinalIgnoreCase) ||
            !DiagramBindings.TryGetColumn(diagram, "value", out var measure))
        {
            return false;
        }

        // Tables are row-level by default: aggregate only when explicitly declared.
        if (!diagram.Properties.TryGetValue("aggregate", out var aggregateRaw) ||
            string.IsNullOrWhiteSpace(aggregateRaw) ||
            !TryResolveAggregateFn(diagram, "SUM", out var aggregate))
        {
            return false;
        }

        var columns = diagram.Properties.TryGetValue("columns", out var raw)
            ? raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            : [];
        if (columns.Length == 0)
        {
            return false;
        }

        var groupColumns = columns
            .Where(c => !string.Equals(c, measure, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (groupColumns.Count == 0)
        {
            // Nothing to group by (the measure is the only column) — row level is meaningless.
            return false;
        }

        var parts = groupColumns
            .Select(c => c)
            .Append($"{aggregate}({measure}) AS {measure}")
            .ToList();
        selectList = string.Join(", ", parts);
        groupBy = "GROUP BY " + string.Join(", ", groupColumns);
        return true;
    }

    /// <summary>
    /// Scalar KPI (<c>number</c>): filter first, then <c>SUM|MAX|MIN|AVG(value)</c>
    /// (no GROUP BY) so day-grain views roll up over the bound period.
    /// <c>aggregate = none</c> keeps row-level select (first-row display).
    /// </summary>
    private static bool TryBuildScalarAggregateSelect(DiagramDefinition diagram, out string selectList)
    {
        selectList = string.Empty;

        if (!string.Equals(diagram.Kind, "number", StringComparison.OrdinalIgnoreCase) ||
            !DiagramBindings.TryGetColumn(diagram, "value", out var measure))
        {
            return false;
        }

        if (!TryResolveAggregateFn(diagram, "SUM", out var aggregate))
        {
            return false;
        }

        selectList = aggregate is "COUNT"
            ? $"COUNT({measure}) AS {measure}"
            : $"{aggregate}({measure}) AS {measure}";
        return true;
    }

    /// <summary>
    /// Returns false when aggregation is explicitly disabled (<c>none</c>/<c>raw</c>).
    /// </summary>
    private static bool TryResolveAggregateFn(DiagramDefinition diagram, string defaultFn, out string sqlFn)
    {
        sqlFn = defaultFn;
        if (!diagram.Properties.TryGetValue("aggregate", out var raw) ||
            string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "sum":
                sqlFn = "SUM";
                return true;
            case "max":
                sqlFn = "MAX";
                return true;
            case "min":
                sqlFn = "MIN";
                return true;
            case "avg":
            case "average":
            case "mean":
                sqlFn = "AVG";
                return true;
            case "count":
                sqlFn = "COUNT";
                return true;
            case "none":
            case "raw":
            case "first":
                return false;
            default:
                throw new InvalidOperationException(
                    $"Diagram number aggregate '{raw}' is not supported (sum|max|min|avg|count|none).");
        }
    }

    /// <summary>
    /// Category charts (bar/pie/donut without series/x_step): filter first, then
    /// <c>SUM(measure) GROUP BY category</c> so day-grain views roll up over the bound period.
    /// </summary>
    private static bool TryBuildCategoryAggregateSelect(
        DiagramDefinition diagram,
        out string selectList,
        out string groupBy)
    {
        selectList = string.Empty;
        groupBy = string.Empty;

        if (!ShouldAggregateCategoryTotals(diagram) ||
            !DiagramBindings.TryGetColumn(diagram, "x", out var category) ||
            !DiagramBindings.TryGetColumn(diagram, "y", out var measure))
        {
            return false;
        }

        var parts = new List<string>
        {
            category,
            $"SUM({measure}) AS {measure}",
        };
        var groupParts = new List<string> { category };

        if (DiagramBindings.TryGetColumn(diagram, "reference", out var reference))
        {
            // Purchased seats / caps are not additive across days.
            parts.Add($"MAX({reference}) AS {reference}");
        }

        if (DiagramBindings.TryGetColumn(diagram, "color", out var color))
        {
            parts.Add($"MAX({color}) AS {color}");
        }

        selectList = string.Join(", ", parts);
        groupBy = "GROUP BY " + string.Join(", ", groupParts);
        return true;
    }

    /// <summary>
    /// Keep ORDER BY columns available after GROUP BY via MAX(col) AS col
    /// (e.g. utilization_pct on stakeholder bars).
    /// </summary>
    private static string AppendOrderByAggregates(
        string selectList,
        DiagramDefinition diagram,
        string groupBy)
    {
        if (!diagram.Properties.TryGetValue("sort", out var orderBy) ||
            string.IsNullOrWhiteSpace(orderBy))
        {
            return selectList;
        }

        var grouped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in groupBy.Replace("GROUP BY", "", StringComparison.OrdinalIgnoreCase)
                     .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            grouped.Add(token);
        }

        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in selectList.Split(',', StringSplitOptions.TrimEntries))
        {
            var asIdx = part.LastIndexOf(" AS ", StringComparison.OrdinalIgnoreCase);
            selected.Add(asIdx >= 0 ? part[(asIdx + 4)..].Trim() : part.Trim());
        }

        var extras = new List<string>();
        foreach (var segment in orderBy.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var column = segment.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
            if (string.IsNullOrWhiteSpace(column) ||
                grouped.Contains(column) ||
                selected.Contains(column) ||
                !IsSimpleSqlIdent(column))
            {
                continue;
            }

            extras.Add($"MAX({column}) AS {column}");
            selected.Add(column);
        }

        return extras.Count == 0 ? selectList : selectList + ", " + string.Join(", ", extras);
    }

    private static bool IsSimpleSqlIdent(string value)
    {
        if (value.Length == 0 || (!char.IsLetter(value[0]) && value[0] != '_'))
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (!char.IsLetterOrDigit(ch) && ch is not '_' and not '.')
            {
                return false;
            }
        }

        return true;
    }

    private static bool ShouldAggregateCategoryTotals(DiagramDefinition diagram)
    {
        if (!DiagramBindings.IsCategoryChart(diagram.Kind))
        {
            return false;
        }

        if (diagram.Properties.ContainsKey("x_step"))
        {
            return false;
        }

        if (diagram.Properties.TryGetValue("series", out var series) &&
            !string.IsNullOrWhiteSpace(series))
        {
            return false;
        }

        return true;
    }

    private static string BuildXlsxOpenRowSet(
        DataSourceDefinition source,
        string? specDirectory,
        ISqlDialectBackend dialect)
    {
        if (!string.Equals(dialect.Id, "tsql", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "datasource xlsx is SQL Server OPENROWSET and requires sqldialect = tsql.");
        }

        var path = TSqlXlsxOpenRowSet.ResolvePath(source.Value, specDirectory);
        return TSqlXlsxOpenRowSet.Format(path, source.Sheet?.Value);
    }

    private static string WrapSqlDataSource(string rawSql)
    {
        SqlReadOnlyValidator.ValidateSqlBody(rawSql);
        return $"({rawSql.Trim().TrimEnd(';')}) AS _dashspec_q";
    }

    /// <summary>Field filters need <c>table.column</c> to query DISTINCT options (wire-only / click-set filters may omit the table).</summary>
    public static bool CanLoadDistinctFieldOptions(FilterDefinition filter)
    {
        var columnReference = filter.ColumnReference?.Value;
        if (filter.Kind != FilterKind.Field || string.IsNullOrWhiteSpace(columnReference))
        {
            return false;
        }

        var lastDot = columnReference.LastIndexOf('.');
        return lastDot > 0 && lastDot < columnReference.Length - 1;
    }

    public static string BuildDistinctFieldSql(FilterDefinition filter)
    {
        return BuildDistinctFieldSql(filter, null);
    }

    /// <summary>presentation/filter/filters-as-flow-nodes cascade domains: when the filter declares
    /// <c>depends</c>, the option domain is constrained by the depended filter's
    /// current selection — the predicate derived from types (field → equality on
    /// the depended filter's column). An empty selection means "nothing chosen
    /// yet": no predicate, the domain stays the full distinct.</summary>
    public static string BuildDistinctFieldSql(
        FilterDefinition filter,
        IReadOnlyDictionary<string, FilterDefinition>? filterDefinitions,
        IReadOnlyList<string>? dependedSelection = null)
    {
        if (!CanLoadDistinctFieldOptions(filter))
        {
            var columnReference = filter.ColumnReference?.Value;
            throw new ArgumentException(
                filter.Kind != FilterKind.Field || string.IsNullOrWhiteSpace(columnReference)
                    ? "Field filter requires column reference."
                    : $"Invalid column reference '{columnReference}'.",
                nameof(filter));
        }

        var columnRef = filter.ColumnReference!.Value;
        var lastDot = columnRef.LastIndexOf('.');

        var table = columnRef[..lastDot];
        var column = columnRef[(lastDot + 1)..];

        var predicate = BuildDependsPredicate(filter, filterDefinitions, dependedSelection);
        var where = predicate is null
            ? $"{column} IS NOT NULL"
            : $"{column} IS NOT NULL AND {predicate}";

        return $"SELECT DISTINCT {column} AS value FROM {table} WHERE {where} ORDER BY {column}";
    }

    private static string? BuildDependsPredicate(
        FilterDefinition filter,
        IReadOnlyDictionary<string, FilterDefinition>? filterDefinitions,
        IReadOnlyList<string>? dependedSelection)
    {
        if (filter.DependsOn is not { } dependsOn || string.IsNullOrWhiteSpace(dependsOn.Value))
        {
            return null;
        }

        // `report.<id>` resolves against the report-scope dictionary; a bare id is a sibling.
        var targetName = dependsOn.Value.StartsWith("report.", StringComparison.OrdinalIgnoreCase)
            ? dependsOn.Value["report.".Length..]
            : dependsOn.Value;

        if (filterDefinitions is null
            || !filterDefinitions.TryGetValue(targetName, out var target)
            || target is null)
        {
            throw new ArgumentException(
                $"Filter '{filter.Name}' depends on '{dependsOn.Value}', but no such filter is declared.",
                nameof(filter));
        }

        var targetColumn = target.ColumnReference?.Value;
        if (target.Kind != FilterKind.Field || string.IsNullOrWhiteSpace(targetColumn))
        {
            throw new ArgumentException(
                $"Filter '{filter.Name}' depends on '{target.Name}', which is not a field filter with a column reference.",
                nameof(filter));
        }

        if (dependedSelection is null || dependedSelection.Count == 0)
        {
            return null;
        }

        var values = string.Join(", ", dependedSelection.Select(v => "'" + v.Replace("'", "''") + "'"));
        return $"{targetColumn} IN ({values})";
    }

    private static string ResolveSelectColumns(
        CardDefinition card,
        RowTypeSchema? rowSchema = null,
        IReadOnlyDictionary<string, FilterDefinition>? filterDefinitions = null)
    {
        if (string.Equals(card.Diagram.Kind, "table", StringComparison.OrdinalIgnoreCase))
        {
            if (card.Diagram.Properties.TryGetValue("columns", out var columns))
            {
                return columns;
            }

            return "*";
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in DiagramBindings.SelectedSqlColumns(card.Diagram, card.Tooltip?.Value))
        {
            names.Add(column);
        }

        if (card.LocalFilters is { Count: > 0 } &&
            rowSchema is not null &&
            filterDefinitions is not null)
        {
            foreach (var localName in card.LocalFilters)
            {
                if (filterDefinitions.TryGetValue(localName, out var def) &&
                    def.Kind is FilterKind.Field)
                {
                    var col = ResolveColumnName(def.ColumnReference?.Value, def.Name);
                    if (SchemaContainsColumn(rowSchema, col))
                    {
                        names.Add(col);
                    }
                }
            }
        }

        if (names.Count == 0)
        {
            return "*";
        }

        return string.Join(", ", names.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
    }

    private static string ResolveOrderBy(CardDefinition card)
    {
        if (card.Diagram.Properties.TryGetValue("sort", out var orderBy))
        {
            return $"ORDER BY {orderBy}";
        }

        if (string.Equals(card.Diagram.Kind, "gantt", StringComparison.OrdinalIgnoreCase) &&
            DiagramBindings.TryGetColumn(card.Diagram, "from", out var ganttStart))
        {
            return $"ORDER BY {ganttStart}";
        }

        if (DiagramBindings.TryGetColumn(card.Diagram, "x", out var category))
        {
            return $"ORDER BY {category}";
        }

        if (card.Diagram.Properties.TryGetValue("x", out var x))
        {
            return $"ORDER BY {x}";
        }

        return string.Empty;
    }

    /// <summary>
    /// The order of a query: the flow's <c>order</c> step hands the dialect a column and a direction
    /// (runtime-grouping.order-step-arrives-as-order-by); without the step, the diagram's own sort.
    /// </summary>
    private static string ResolveQueryOrder(CardDefinition card, OrderByStepSpec? orderByStep, ISqlDialectBackend dialect) =>
        orderByStep is not null
            ? dialect.FormatOrderBy(orderByStep.By, orderByStep.Direction)
            : ResolveOrderBy(card);

    private static int ResolveTableLimit(
        CardDefinition card,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterDefinitions)
    {
        foreach (var filterName in card.BoundFilters)
        {
            if (!filterDefinitions.TryGetValue(filterName, out var definition) ||
                definition.Kind is not FilterKind.Top)
            {
                continue;
            }

            return TopLimitDefaults.Resolve(definition, filters.GetTop(filterName));
        }

        if (card.Diagram.Properties.TryGetValue("limit", out var raw) &&
            int.TryParse(raw, out var limit) &&
            limit is > 0 and <= TopLimitDefaults.DefaultMax)
        {
            return limit;
        }

        // Tables carry their full set: the grid pages in memory over the payload and the
        // connector's max_rows stays the hard guard — the 500 default is for charts' tops.
        return DiagramKindRegistry.TryResolve(card.Diagram.Kind, out var kindInfo) &&
               kindInfo.DataFamily is DashSpec.Modeling.Parse.Diagram.DataFamilyIds.Table
            ? 0
            : 500;
    }

    private static void AppendBoundFilters(
        StringBuilder whereBuilder,
        CardDefinition card,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterDefinitions,
        List<QueryParameter> parameters,
        ISqlDialectBackend dialect,
        CardCellDrillOverlay? cellDrillOverlay,
        RowTypeSchema rowSchema,
        FilterDeriveRules? filterDerives)
    {
        // presentation/filter/derive-from-source-grain (scope page): the derive rules of the card's own page —
        // a page-scoped rule resolves for its page only, so the page id rides with the card.
        var pageId = card.PageId?.Value;
        // presentation/filter/click-wiring-ssot (click wiring SSOT): the overlay is scoped by its own click binds —
        // it applies even when the filter is not flow-bound to this slot. A missing
        // flow line used to silently drop the overlay and render the drill unfiltered.
        var filterNames = cellDrillOverlay is null || cellDrillOverlay.IsEmpty
            ? card.BoundFilters
            : card.BoundFilters
                .Concat(cellDrillOverlay.FilterNames.Where(name =>
                    !card.BoundFilters.Contains(name, StringComparer.OrdinalIgnoreCase)))
                .ToList();

        foreach (var filterName in filterNames)
        {
            if (!filterDefinitions.TryGetValue(filterName, out var definition) ||
                definition.Kind is not FilterKind.Date and not FilterKind.Field)
            {
                continue;
            }

            // presentation/filter/derive-from-source-grain (usage_date from period_start): derived target filter is a
            // UI-level alias — when the source row schema lacks the target column, push the
            // clause on the derive SOURCE column with the target's values.
            var sqlDefinition = definition;
            var derived = false;
            if (!SchemaContainsColumn(rowSchema, ResolveColumnName(definition.ColumnReference?.Value, definition.Name)) &&
                filterDerives is not null &&
                filterDerives.TryResolve(filterName, pageId, out var derive) &&
                !string.IsNullOrWhiteSpace(derive.SourceFilter))
            {
                FilterDefinition? sourceDefinition = null;
                var sourceColumnKnown = filterDefinitions.TryGetValue(derive.SourceFilter, out sourceDefinition)
                    ? SchemaContainsColumn(rowSchema, ResolveColumnName(sourceDefinition.ColumnReference?.Value, sourceDefinition.Name))
                    : SchemaContainsColumn(rowSchema, derive.SourceFilter);
                if (sourceColumnKnown)
                {
                    sqlDefinition = sourceDefinition ?? definition.WithColumnReference(
                        Microsoft.FSharp.Core.FSharpOption<string>.Some(derive.SourceFilter));
                    derived = true;
                }
            }

            // The row type declares this slot's shape (the typed flows): a filter whose
            // column the type does not carry — and no derive maps onto it — does not
            // apply to this query. The list views (WhitelistAppRow: app_name) stay
            // untouched by the period filter; the metric slots (AppUsersMonthRow) filter.
            var effectiveColumn = ResolveColumnName(sqlDefinition.ColumnReference?.Value, sqlDefinition.Name);
            if (!derived && !SchemaContainsColumn(rowSchema, effectiveColumn))
            {
                continue;
            }

            var clause = derived
                ? BuildDerivedClause(definition, sqlDefinition, filters, parameters, dialect, cellDrillOverlay, pageId)
                : BuildClause(definition, filters, parameters, dialect, cellDrillOverlay, pageId);
            if (clause is null)
            {
                continue;
            }

            whereBuilder.Append(" AND ").Append(clause);
        }
    }

    private static string? BuildDerivedClause(
        FilterDefinition target,
        FilterDefinition source,
        FilterState filters,
        List<QueryParameter> parameters,
        ISqlDialectBackend dialect,
        CardCellDrillOverlay? cellDrillOverlay,
        string? pageId)
    {
        return target.Kind switch
        {
            FilterKind.Date when cellDrillOverlay?.TryGetDate(target.Name, out var drillDate) == true =>
                BuildDateClause(drillDate, source, filters, parameters, dialect),
            FilterKind.Field when cellDrillOverlay?.TryGetField(target.Name, out var drillField) == true =>
                BuildFieldClause(new FieldFilterValue(drillField.ToList()), source, parameters),
            FilterKind.Date => BuildDateClause(filters.GetDate(target.Name, pageId), source, filters, parameters, dialect),
            FilterKind.Field => BuildFieldClause(filters.GetField(target.Name), source, parameters),
            _ => null,
        };
    }

    private static bool SchemaContainsColumn(RowTypeSchema schema, string column)
    {
        foreach (var field in schema.Fields)
        {
            if (string.Equals(field.Name, column, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var dot = column.LastIndexOf('.');
            if (dot >= 0 && string.Equals(field.Name, column[(dot + 1)..], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    // presentation/filter/derive-from-source-grain: the same scoped rules the session's filter state was built with.
    private static FilterDeriveRules ResolveFilterDerives(DashboardDocument document) =>
        FilterDeriveIndex.Of(document);

    private static string? BuildClause(
        FilterDefinition definition,
        FilterState filters,
        List<QueryParameter> parameters,
        ISqlDialectBackend dialect,
        CardCellDrillOverlay? cellDrillOverlay,
        string? pageId)
    {
        return definition.Kind switch
        {
            FilterKind.Date when cellDrillOverlay?.TryGetDateTimeRange(definition.Name, out var drillRange) == true =>
                BuildDateTimeRangeClause(definition, drillRange, parameters),
            FilterKind.Date when cellDrillOverlay?.TryGetDate(definition.Name, out var drillDate) == true =>
                BuildDateClause(drillDate, definition, filters, parameters, dialect),
            FilterKind.Field when cellDrillOverlay?.TryGetField(definition.Name, out var drillField) == true =>
                BuildFieldClause(new FieldFilterValue(drillField.ToList()), definition, parameters),
            FilterKind.Date => BuildDateClause(filters.GetDate(definition.Name, pageId), definition, filters, parameters, dialect),
            FilterKind.Field => BuildFieldClause(filters.GetField(definition.Name), definition, parameters),
            _ => null,
        };
    }

    private static string ResolveColumnName(string? columnReference, string fallback)
    {
        if (string.IsNullOrWhiteSpace(columnReference))
        {
            return fallback;
        }

        var lastDot = columnReference.LastIndexOf('.');
        return lastDot >= 0 ? columnReference[(lastDot + 1)..] : columnReference;
    }

    private static string BuildDateTimeRangeClause(
        FilterDefinition definition,
        (DateTime From, DateTime To) range,
        List<QueryParameter> parameters)
    {
        var variable = definition.Name;
        var column = ResolveColumnName(definition.ColumnReference?.Value, variable);

        var fromParam = $"@{variable}_from";
        var toParam = $"@{variable}_to";
        parameters.Add(new QueryParameter(fromParam, range.From));
        parameters.Add(new QueryParameter(toParam, range.To));

        // Диапазон ячейки heatmap — точный полуинтервал [from, to): верхняя граница — уже
        // эксклюзивный инстант (следующий бакет вида). Суточный сдвиг диалекта
        // (FormatDateRangeUpperExclusive) здесь не нужен — тот смысл для DateOnly-дней.
        return $"{column} >= {fromParam} AND {column} < {toParam}";
    }

    private static string? BuildDateClause(
        DateRangeValue? range,
        FilterDefinition definition,
        FilterState filters,
        List<QueryParameter> parameters,
        ISqlDialectBackend dialect)
    {
        if (range is null)
        {
            return null;
        }

        var variable = definition.Name;
        var column = ResolveColumnName(definition.ColumnReference?.Value, variable);

        if (!string.IsNullOrWhiteSpace(definition.GrainFilterName?.Value))
        {
            var grain = PeriodAnchorResolver.TryReadGrain(filters, definition.GrainFilterName?.Value);
            var anchor = PeriodAnchorResolver.ResolveAnchor(range.Value.From, grain);
            var param = $"@{variable}_anchor";
            // Один и тот же якорный фильтр доходит до цепочки дважды — как производный (usage_date
            // through period_start) и как собственный period_start; предикат одинаковый, поэтому
            // объявление параметра в батче должно остаться одним, иначе SQL отклоняет запрос.
            if (!parameters.Any(p => string.Equals(p.Name, param, StringComparison.OrdinalIgnoreCase)))
            {
                parameters.Add(new QueryParameter(param, anchor));
            }
            return $"{column} = {param}";
        }

        var fromParam = $"@{variable}_from";
        var toParam = $"@{variable}_to";
        parameters.Add(new QueryParameter(fromParam, range.Value.From));
        parameters.Add(new QueryParameter(toParam, range.Value.To));

        var upperExclusive = dialect.FormatDateRangeUpperExclusive(toParam);

        return $"{column} >= {fromParam} AND {column} < {upperExclusive}";
    }

    private static string? BuildFieldClause(
        FieldFilterValue? field,
        FilterDefinition definition,
        List<QueryParameter> parameters)
    {
        if (field is null || !field.Value.HasSelection)
        {
            return null;
        }

        var variable = definition.Name;
        var column = ResolveColumnName(definition.ColumnReference?.Value, variable);

        if (field.Value.Values.Count == 1)
        {
            var param = $"@{variable}_0";
            parameters.Add(new QueryParameter(param, field.Value.Values[0]));
            return $"{column} = {param}";
        }

        var placeholders = new List<string>();
        for (var i = 0; i < field.Value.Values.Count; i++)
        {
            var param = $"@{variable}_{i}";
            placeholders.Add(param);
            parameters.Add(new QueryParameter(param, field.Value.Values[i]));
        }

        return $"{column} IN ({string.Join(", ", placeholders)})";
    }

    private static void AppendWorkWindowClip(
        StringBuilder whereBuilder,
        ReportTimePolicy? reportTimePolicy,
        ISqlDialectBackend dialect)
    {
        if (reportTimePolicy is null)
        {
            return;
        }

        var predicate = WorkWindowSql.TryBuildWorkClipPredicate(reportTimePolicy, dialect.Id);
        if (string.IsNullOrWhiteSpace(predicate))
        {
            return;
        }

        whereBuilder.Append(" AND ").Append(predicate);
    }
}
