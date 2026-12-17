namespace DashSpec.Abstractions.Viz;

/// <summary>Host viz renderer. External DLLs implement this contract. The renderer knows
/// everything about its own drawing: the families it draws and the guests it hands work to
/// (renderer-resolution ADR); the stack only supplies controls and theme.</summary>
public interface IVizPlugin
{
    string Id { get; }

    /// <summary>Data families this renderer draws (chart, table, scalar, gantt, form, …).</summary>
    IReadOnlyList<string> Families => [];

    /// <summary>Kind id → guest renderer id: kinds this renderer, when it is the host, hands to a guest.</summary>
    IReadOnlyDictionary<string, string> KindDelegations => EmptyMap.Value;

    /// <summary>Family id → guest renderer id: families this renderer, when it is the host, hands to a guest.</summary>
    IReadOnlyDictionary<string, string> FamilyDelegations => EmptyMap.Value;
}

internal static class EmptyMap
{
    public static readonly IReadOnlyDictionary<string, string> Value = new Dictionary<string, string>();
}