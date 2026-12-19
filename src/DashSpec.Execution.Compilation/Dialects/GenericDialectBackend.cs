namespace DashSpec.Execution.Compilation.Dialects;

/// <summary>Unknown engines: same fragments as T-SQL per data/sql-dialect/datasource-and-dialect.</summary>
public sealed class GenericDialectBackend : TSqlDialectBackend
{
    public override string Id => "generic";
}
