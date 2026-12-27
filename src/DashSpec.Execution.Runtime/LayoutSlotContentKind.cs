namespace DashSpec.Execution.Runtime;

/// <summary>What occupies a grid slot; dispatch key for host/plugin renderers (presentation/layout/unified-slot-plane).</summary>
public enum LayoutSlotContentKind
{
    Card,
    Nest,
    Group,
    Filter,
    PrimaryDiagram,
    SecondaryDiagram,
    Legend,
}
