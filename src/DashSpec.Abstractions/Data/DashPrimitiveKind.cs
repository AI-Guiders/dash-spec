namespace DashSpec.Abstractions.Data;

/// <summary>Closed primitive set at the row wire boundary (data/types/dashflow-type-system, Canonical DashSpec types).</summary>
public enum DashPrimitiveKind
{
    Bool = 1,
    Int = 2,
    Decimal = 3,
    String = 4,
    Duration = 5,
    Date = 6,
    Time = 7,
    DateTime = 8,
}
