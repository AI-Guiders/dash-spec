namespace DashSpec.Abstractions.Viz;

/// <summary>Host viz renderer. External DLLs implement this contract. The renderer knows what it
/// draws; the stack only supplies controls and theme.</summary>
public interface IVizPlugin
{
    string Id { get; }

    /// <summary>Data families this renderer draws (chart, table, scalar, gantt, matrix, form, …).
    /// One family — one renderer.</summary>
    IReadOnlyList<string> Families { get; }
}